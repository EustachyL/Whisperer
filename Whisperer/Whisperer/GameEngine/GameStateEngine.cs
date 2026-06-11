using Whisperer.Abstractions;
using Whisperer.Models.Game;
using Whisperer.Models.Scenario;

namespace Whisperer.GameEngine;

public class GameStateEngine : IGameStateEngine
{
    private readonly IScenarioLoader _loader;
    private readonly ITelemetryLogger _telemetry;
    private GameStateMutable _state = new();
    private RuleBookValidator? _validator;
    private IReadOnlyDictionary<string, ItemDefinition> _items = new Dictionary<string, ItemDefinition>();
    private IReadOnlyDictionary<string, NpcDefinition> _npcs = new Dictionary<string, NpcDefinition>();
    private IReadOnlyDictionary<string, SceneDefinition> _sceneCache = new Dictionary<string, SceneDefinition>();
    private readonly SemaphoreSlim _lock = new(1, 1);

    public event EventHandler? StateChanged;

    public GameStateEngine(IScenarioLoader loader, ITelemetryLogger telemetry)
    {
        _loader = loader;
        _telemetry = telemetry;
    }

    public async Task InitializeAsync()
    {
        _state = new GameStateMutable();

        var ruleBook = await _loader.LoadRuleBookAsync();
        _validator = new RuleBookValidator(ruleBook);
        _items = await _loader.LoadItemsAsync();
        _npcs = await _loader.LoadNpcsAsync();

        // Initialize NPC relations from definitions
        foreach (var npc in _npcs.Values)
            _state.NpcRelations[npc.NpcId] = npc.BaseRelation;

        // Pre-load every reachable scene so GetAvailableExits() stays correct after a
        // transition. CurrentSceneId changes when a scene transition is applied, but the
        // engine never reloads scenes on its own – without this BFS the cache would only
        // hold the start scene and GetAvailableExits() (used by CognitiveAgent's
        // TransitionToScene tool) would return empty for every later scene.
        var sceneCache = new Dictionary<string, SceneDefinition>();
        var toVisit = new Queue<string>();
        toVisit.Enqueue(_state.CurrentSceneId);
        while (toVisit.Count > 0)
        {
            var sceneId = toVisit.Dequeue();
            if (sceneCache.ContainsKey(sceneId)) continue;
            var scene = await _loader.LoadSceneAsync(sceneId);
            sceneCache[sceneId] = scene;
            foreach (var exit in scene.AvailableExits)
                toVisit.Enqueue(exit);
        }
        _sceneCache = sceneCache;

        // Give player a default inventory for the research scenario
        _state.Inventory.Add(new InventoryItem("iron_sword"));
        _state.Inventory.Add(new InventoryItem("gold_coin_pouch"));
        _state.Inventory.Add(new InventoryItem("royal_letter"));
    }

    public GameState GetCurrentState() => _state.ToSnapshot();
    public PlayerStats GetPlayerStats() => new(_state.Health, _state.MaxHealth, _state.Mana, _state.MaxMana);
    public IReadOnlyList<InventoryItem> GetInventory() => _state.Inventory.AsReadOnly();
    public ItemDefinition? GetItemProperties(string itemId) => _items.TryGetValue(itemId, out var item) ? item : null;
    public NpcDefinition? GetNpcProperties(string npcId) => _npcs.TryGetValue(npcId, out var npc) ? npc : null;
    public bool GetWorldFlag(string key) => _state.WorldFlags.TryGetValue(key, out var val) && val;
    public IReadOnlyList<string> GetAvailableExits()
    {
        if (_sceneCache.TryGetValue(_state.CurrentSceneId, out var scene))
            return scene.AvailableExits;
        return Array.Empty<string>();
    }

    public async Task<CommandResult> ExecuteCommandAsync(GameStateCommand command, int turnId = 0)
    {
        await _lock.WaitAsync();
        try
        {
            var result = _validator?.Validate(_state, command) ?? CommandResult.Ok;
            if (!result.Success)
            {
                _telemetry.LogViolation("RULE_VIOLATION", turnId, "engine", result.ViolationReason ?? "unknown");
                return result;
            }
            ApplyCommand(command);
            StateChanged?.Invoke(this, EventArgs.Empty);
            return CommandResult.Ok;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<CommandResult> ExecuteCommandsAsync(IEnumerable<GameStateCommand> commands, int turnId = 0)
    {
        var list = commands.ToList();
        await _lock.WaitAsync();
        try
        {
            // Validate all first (atomic)
            foreach (var cmd in list)
            {
                var result = _validator?.Validate(_state, cmd) ?? CommandResult.Ok;
                if (!result.Success)
                {
                    _telemetry.LogViolation("RULE_VIOLATION", turnId, "engine", result.ViolationReason ?? "unknown");
                    return result;
                }
            }
            // Apply all
            foreach (var cmd in list)
                ApplyCommand(cmd);

            StateChanged?.Invoke(this, EventArgs.Empty);
            return CommandResult.Ok;
        }
        finally
        {
            _lock.Release();
        }
    }

    private void ApplyCommand(GameStateCommand command)
    {
        switch (command)
        {
            case ModifyHealthCommand c:
                _state.Health = Math.Clamp(_state.Health + c.Delta, 0, _state.MaxHealth);
                break;
            case ModifyManaCommand c:
                _state.Mana = Math.Clamp(_state.Mana + c.Delta, 0, _state.MaxMana);
                break;
            case AddInventoryCommand c:
                _state.Inventory.Add(new InventoryItem(c.ItemId));
                break;
            case RemoveInventoryCommand c:
                var item = _state.Inventory.FirstOrDefault(i => i.ItemId == c.ItemId);
                if (item is not null) _state.Inventory.Remove(item);
                break;
            case SetWorldFlagCommand c:
                _state.WorldFlags[c.Key] = c.Value;
                break;
            case TransitionSceneCommand c:
                _state.CurrentSceneId = c.SceneId;
                break;
            case ModifyNpcRelationCommand c:
                _state.NpcRelations[c.NpcId] = _state.NpcRelations.GetValueOrDefault(c.NpcId) + c.Delta;
                break;
        }
    }

    public static List<GameStateCommand> ParseConsequenceString(string consequence)
    {
        var commands = new List<GameStateCommand>();
        if (string.IsNullOrWhiteSpace(consequence)) return commands;

        foreach (var part in consequence.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = part.Trim();
            var colonIdx = trimmed.IndexOf(':');
            if (colonIdx < 0) continue;

            var type = trimmed[..colonIdx].Trim();
            var value = trimmed[(colonIdx + 1)..].Trim();

            GameStateCommand? cmd = type switch
            {
                "modify_health" => new ModifyHealthCommand(int.Parse(value.TrimStart('+'))),
                "modify_mana"   => new ModifyManaCommand(int.Parse(value.TrimStart('+'))),
                "add_item"      => new AddInventoryCommand(value),
                "remove_item"   => new RemoveInventoryCommand(value),
                "transition"    => new TransitionSceneCommand(value),
                "set_flag"      => ParseSetFlag(value),
                "modify_npc"    => ParseModifyNpc(value),
                _ => null
            };

            if (cmd is not null) commands.Add(cmd);
        }

        return commands;
    }

    private static SetWorldFlagCommand ParseSetFlag(string value)
    {
        var eqIdx = value.IndexOf('=');
        if (eqIdx < 0) return new SetWorldFlagCommand(value, true);
        var key = value[..eqIdx];
        var boolVal = !value[(eqIdx + 1)..].Equals("false", StringComparison.OrdinalIgnoreCase);
        return new SetWorldFlagCommand(key, boolVal);
    }

    private static ModifyNpcRelationCommand ParseModifyNpc(string value)
    {
        var eqIdx = value.IndexOf('=');
        if (eqIdx < 0) return new ModifyNpcRelationCommand(value, 0);
        var npcId = value[..eqIdx];
        var delta = int.Parse(value[(eqIdx + 1)..].TrimStart('+'));
        return new ModifyNpcRelationCommand(npcId, delta);
    }
}
