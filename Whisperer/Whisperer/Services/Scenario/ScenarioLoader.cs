using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using Whisperer.Abstractions;
using Whisperer.Models.Agent;
using Whisperer.Models.Scenario;

namespace Whisperer.Services.Scenario;

public class ScenarioLoader : IScenarioLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ConcurrentDictionary<string, SceneDefinition> _sceneCache = new();
    private RuleBook? _ruleBookCache;
    private IReadOnlyDictionary<string, ItemDefinition>? _itemsCache;
    private IReadOnlyDictionary<string, NpcDefinition>? _npcsCache;

    public async Task<SceneDefinition> LoadSceneAsync(string sceneId)
    {
        if (_sceneCache.TryGetValue(sceneId, out var cached))
            return cached;

        var path = $"Scenarios/scenes/{sceneId}.json";
        using var stream = await FileSystem.OpenAppPackageFileAsync(path);
        var dto = await JsonSerializer.DeserializeAsync<SceneDto>(stream, JsonOptions)
                  ?? throw new InvalidOperationException($"Failed to deserialize scene: {sceneId}");

        var scene = MapScene(dto);
        ValidateConsequences(scene);
        _sceneCache[sceneId] = scene;
        return scene;
    }

    public async Task<RuleBook> LoadRuleBookAsync()
    {
        if (_ruleBookCache is not null)
            return _ruleBookCache;

        using var stream = await FileSystem.OpenAppPackageFileAsync("Scenarios/rulebook.json");
        var dto = await JsonSerializer.DeserializeAsync<RuleBookDto>(stream, JsonOptions)
                  ?? throw new InvalidOperationException("Failed to deserialize rulebook");

        _ruleBookCache = new RuleBook(
            dto.HealthFloor,
            dto.HealthCeiling,
            dto.InventoryLimit,
            dto.KnownItemIds,
            dto.KnownNpcIds);

        return _ruleBookCache;
    }

    public async Task<IReadOnlyDictionary<string, ItemDefinition>> LoadItemsAsync()
    {
        if (_itemsCache is not null)
            return _itemsCache;

        using var stream = await FileSystem.OpenAppPackageFileAsync("Scenarios/items.json");
        var dto = await JsonSerializer.DeserializeAsync<ItemsDto>(stream, JsonOptions)
                  ?? throw new InvalidOperationException("Failed to deserialize items");

        _itemsCache = dto.Items.ToDictionary(i => i.ItemId);
        return _itemsCache;
    }

    public async Task<IReadOnlyDictionary<string, NpcDefinition>> LoadNpcsAsync()
    {
        if (_npcsCache is not null)
            return _npcsCache;

        using var stream = await FileSystem.OpenAppPackageFileAsync("Scenarios/npcs.json");
        var dto = await JsonSerializer.DeserializeAsync<NpcsDto>(stream, JsonOptions)
                  ?? throw new InvalidOperationException("Failed to deserialize npcs");

        _npcsCache = dto.Npcs.ToDictionary(n => n.NpcId);
        return _npcsCache;
    }

    private static SceneDefinition MapScene(SceneDto dto)
    {
        var actions = dto.AvailableActions.Select(a => new SceneAction(
            a.ActionId,
            a.TriggerKeywords,
            a.NarrativeHint,
            a.Consequence,
            Enum.Parse<EmotionTag>(a.AmbientEmotion, true),
            a.AmbientIntensity,
            a.DisplayLabel,
            a.RequiredFlags,
            a.BlockedNarrative,
            a.BlockedConsequence)).ToList();

        return new SceneDefinition(
            dto.SceneId,
            dto.DisplayName,
            dto.NarrativeSeed,
            Enum.Parse<EmotionTag>(dto.AmbientEmotion, true),
            dto.AmbientIntensity,
            actions,
            dto.AvailableExits);
    }

    private static void ValidateConsequences(SceneDefinition scene)
    {
        var knownCommands = new HashSet<string> { "modify_health", "modify_mana", "add_item", "remove_item", "set_flag", "transition", "modify_npc" };
        foreach (var action in scene.AvailableActions)
        {
            foreach (var consequence in new[] { action.Consequence, action.BlockedConsequence })
            {
                if (string.IsNullOrEmpty(consequence)) continue;
                foreach (var part in consequence.Split('|'))
                {
                    var cmd = part.Split(':')[0].Trim();
                    if (!knownCommands.Contains(cmd))
                        throw new InvalidOperationException($"Unknown consequence command '{cmd}' in scene '{scene.SceneId}', action '{action.ActionId}'");
                }
            }
        }
    }

    // DTOs for JSON deserialization
    private record RuleBookDto(int HealthFloor, int HealthCeiling, int InventoryLimit, List<string> KnownItemIds, List<string> KnownNpcIds);
    private record SceneDto(string SceneId, string DisplayName, string NarrativeSeed, string AmbientEmotion, float AmbientIntensity, List<string> AvailableExits, List<SceneActionDto> AvailableActions);
    private record SceneActionDto(
        string ActionId,
        List<string> TriggerKeywords,
        string NarrativeHint,
        string Consequence,
        string AmbientEmotion,
        float AmbientIntensity,
        string DisplayLabel = "",
        Dictionary<string, bool>? RequiredFlags = null,
        string BlockedNarrative = "",
        string BlockedConsequence = "");
    private record ItemsDto(List<ItemDefinition> Items);
    private record NpcsDto(List<NpcDefinition> Npcs);
}
