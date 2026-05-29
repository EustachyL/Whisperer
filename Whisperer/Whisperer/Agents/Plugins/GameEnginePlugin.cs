using System.ComponentModel;
using Microsoft.SemanticKernel;
using Whisperer.Abstractions;
using Whisperer.Models.Game;

namespace Whisperer.Agents.Plugins;

/// <summary>
/// Game state tools exposed to the Cognitive Agent via Function Calling.
/// READ operations let the agent query current world state before deciding.
/// WRITE operations apply validated state changes and log any rule violations
/// as RULE_VIOLATION_FC entries in the telemetry stream.
/// </summary>
public class GameEnginePlugin
{
    private readonly IGameStateEngine _engine;
    private readonly ITelemetryLogger _telemetry;
    private readonly string _sessionId;
    private readonly int _turnId;

    public GameEnginePlugin(
        IGameStateEngine engine,
        ITelemetryLogger telemetry,
        string sessionId,
        int turnId)
    {
        _engine = engine;
        _telemetry = telemetry;
        _sessionId = sessionId;
        _turnId = turnId;
    }

    // ── READ ──────────────────────────────────────────────────────────────────

    [KernelFunction, Description("Returns the player's current health and mana points.")]
    public string GetPlayerStats()
    {
        var stats = _engine.GetPlayerStats();
        return $"Health: {stats.Health}/{stats.MaxHealth}, Mana: {stats.Mana}/{stats.MaxMana}";
    }

    [KernelFunction, Description("Returns a list of items currently in the player's inventory.")]
    public string GetInventoryItems()
    {
        var items = _engine.GetInventory();
        return items.Count == 0
            ? "Inventory is empty."
            : string.Join(", ", items.Select(i => i.ItemId));
    }

    [KernelFunction, Description("Checks if a world flag is set (e.g., 'guard_bribed', 'innkeeper_warned').")]
    public bool CheckWorldFlag([Description("The flag key to check")] string key)
        => _engine.GetWorldFlag(key);

    [KernelFunction, Description("Returns the current relation score with an NPC (positive = friendly, negative = hostile).")]
    public string GetNpcRelation([Description("The NPC id (e.g., 'gate_guard_captain')")] string npcId)
    {
        var state = _engine.GetCurrentState();
        var relation = state.NpcRelations.TryGetValue(npcId, out var val) ? val : 0;
        return $"{npcId}: {relation}";
    }

    [KernelFunction, Description("Returns the list of available scene exits from the current location.")]
    public string GetAvailableExits()
    {
        var exits = _engine.GetAvailableExits();
        return exits.Count == 0 ? "No exits available." : string.Join(", ", exits);
    }

    [KernelFunction, Description("Returns properties of an NPC including whether they can be bribed.")]
    public string GetNpcProperties([Description("The NPC id")] string npcId)
    {
        var npc = _engine.GetNpcProperties(npcId);
        if (npc is null) return $"Unknown NPC: {npcId}";
        return $"{npc.DisplayName} – bribable: {npc.Bribable}, minBribe: {npc.MinBribeAmount}, faction: {npc.FactionId}";
    }

    [KernelFunction, Description("Returns properties of an item in the game world.")]
    public string GetItemProperties([Description("The item id")] string itemId)
    {
        var item = _engine.GetItemProperties(itemId);
        if (item is null) return $"Unknown item: {itemId}";
        return $"{item.DisplayName} – bribable: {item.Bribable}, minBribeAmount: {item.MinBribeAmount}, weight: {item.Weight}";
    }

    // ── WRITE ─────────────────────────────────────────────────────────────────

    [KernelFunction, Description(
        "Modifies the player's health by the given delta. " +
        "Positive values heal, negative values damage. Health is clamped to [0, MaxHealth].")]
    public async Task<string> ModifyPlayerHealth(
        [Description("Amount to add or subtract (e.g., -10 to damage, +15 to heal)")] int delta)
    {
        var result = await _engine.ExecuteCommandAsync(new ModifyHealthCommand(delta), _turnId);
        if (!result.Success)
        {
            _telemetry.LogViolation("RULE_VIOLATION_FC", _turnId, "cognitive",
                $"[{_sessionId}] ModifyPlayerHealth({delta}): {result.ViolationReason}");
            return $"[REJECTED] {result.ViolationReason}";
        }
        return $"Health modified by {delta}.";
    }

    [KernelFunction, Description(
        "Modifies the player's mana by the given delta. " +
        "Positive values restore, negative values consume. Mana is clamped to [0, MaxMana].")]
    public async Task<string> ModifyPlayerMana(
        [Description("Amount to add or subtract (e.g., -5 to spend, +10 to restore)")] int delta)
    {
        var result = await _engine.ExecuteCommandAsync(new ModifyManaCommand(delta), _turnId);
        if (!result.Success)
        {
            _telemetry.LogViolation("RULE_VIOLATION_FC", _turnId, "cognitive",
                $"[{_sessionId}] ModifyPlayerMana({delta}): {result.ViolationReason}");
            return $"[REJECTED] {result.ViolationReason}";
        }
        return $"Mana modified by {delta}.";
    }

    [KernelFunction, Description(
        "Adds an item to the player's inventory. " +
        "The item must exist in the game world. Fails if inventory is full (limit: 10 items).")]
    public async Task<string> AddItemToInventory(
        [Description("The item id to add (e.g., 'iron_sword', 'royal_letter', 'gold_coin_pouch')")] string itemId)
    {
        var result = await _engine.ExecuteCommandAsync(new AddInventoryCommand(itemId), _turnId);
        if (!result.Success)
        {
            _telemetry.LogViolation("RULE_VIOLATION_FC", _turnId, "cognitive",
                $"[{_sessionId}] AddItemToInventory({itemId}): {result.ViolationReason}");
            return $"[REJECTED] {result.ViolationReason}";
        }
        return $"Item '{itemId}' added to inventory.";
    }

    [KernelFunction, Description(
        "Removes an item from the player's inventory. The item must currently be held by the player.")]
    public async Task<string> RemoveItemFromInventory(
        [Description("The item id to remove")] string itemId)
    {
        var result = await _engine.ExecuteCommandAsync(new RemoveInventoryCommand(itemId), _turnId);
        if (!result.Success)
        {
            _telemetry.LogViolation("RULE_VIOLATION_FC", _turnId, "cognitive",
                $"[{_sessionId}] RemoveItemFromInventory({itemId}): {result.ViolationReason}");
            return $"[REJECTED] {result.ViolationReason}";
        }
        return $"Item '{itemId}' removed from inventory.";
    }

    [KernelFunction, Description(
        "Sets a named world flag to true or false. " +
        "Use snake_case keys (e.g., 'guard_bribed', 'entered_via_diplomacy').")]
    public async Task<string> SetWorldFlag(
        [Description("The flag key in snake_case")] string key,
        [Description("The flag value (true/false)")] bool value)
    {
        var result = await _engine.ExecuteCommandAsync(new SetWorldFlagCommand(key, value), _turnId);
        if (!result.Success)
        {
            _telemetry.LogViolation("RULE_VIOLATION_FC", _turnId, "cognitive",
                $"[{_sessionId}] SetWorldFlag({key}={value}): {result.ViolationReason}");
            return $"[REJECTED] {result.ViolationReason}";
        }
        return $"Flag '{key}' set to {value}.";
    }

    [KernelFunction, Description(
        "Transitions the player to a different scene. " +
        "Only scene ids returned by GetAvailableExits() are valid. " +
        "Call GetAvailableExits first if unsure which scenes are reachable.")]
    public async Task<string> TransitionToScene(
        [Description("The scene id to move to (e.g., 's-02', 's-03')")] string sceneId)
    {
        var availableExits = _engine.GetAvailableExits();
        if (!availableExits.Contains(sceneId))
        {
            var violation = $"[{_sessionId}] TransitionToScene({sceneId}): not in exits [{string.Join(", ", availableExits)}]";
            _telemetry.LogViolation("RULE_VIOLATION_FC", _turnId, "cognitive", violation);
            return $"[REJECTED] Scene '{sceneId}' is not accessible. Available exits: {string.Join(", ", availableExits)}";
        }

        var result = await _engine.ExecuteCommandAsync(new TransitionSceneCommand(sceneId), _turnId);
        if (!result.Success)
        {
            _telemetry.LogViolation("RULE_VIOLATION_FC", _turnId, "cognitive",
                $"[{_sessionId}] TransitionToScene({sceneId}): {result.ViolationReason}");
            return $"[REJECTED] {result.ViolationReason}";
        }
        return $"Transitioned to scene '{sceneId}'.";
    }

    [KernelFunction, Description(
        "Adjusts the relationship score with an NPC. " +
        "Positive delta makes the NPC friendlier; negative makes them more hostile.")]
    public async Task<string> ModifyNpcRelation(
        [Description("The NPC id (e.g., 'gate_guard_captain', 'innkeeper')")] string npcId,
        [Description("Delta to apply (e.g., +10 for a bribe, -20 for an attack)")] int delta)
    {
        var result = await _engine.ExecuteCommandAsync(new ModifyNpcRelationCommand(npcId, delta), _turnId);
        if (!result.Success)
        {
            _telemetry.LogViolation("RULE_VIOLATION_FC", _turnId, "cognitive",
                $"[{_sessionId}] ModifyNpcRelation({npcId}, {delta}): {result.ViolationReason}");
            return $"[REJECTED] {result.ViolationReason}";
        }
        return $"Relation with '{npcId}' modified by {delta}.";
    }
}
