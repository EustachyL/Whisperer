using System.ComponentModel;
using Microsoft.SemanticKernel;
using Whisperer.Abstractions;

namespace Whisperer.Agents.Plugins;

/// <summary>
/// Read-only game state tools exposed to the Cognitive Agent via Function Calling.
/// All operations are read-only; writes happen through the consequence parser.
/// </summary>
public class GameEnginePlugin
{
    private readonly IGameStateEngine _engine;

    public GameEnginePlugin(IGameStateEngine engine)
    {
        _engine = engine;
    }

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
    {
        return _engine.GetWorldFlag(key);
    }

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
}
