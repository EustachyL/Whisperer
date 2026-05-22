using Whisperer.Models.Game;

namespace Whisperer.GameEngine;

public class GameStateMutable
{
    public int Health { get; set; } = 100;
    public int MaxHealth { get; set; } = 100;
    public int Mana { get; set; } = 100;
    public int MaxMana { get; set; } = 100;
    public string CurrentSceneId { get; set; } = "s-01";
    public List<InventoryItem> Inventory { get; set; } = [];
    public Dictionary<string, bool> WorldFlags { get; set; } = [];
    public Dictionary<string, int> NpcRelations { get; set; } = [];

    public GameState ToSnapshot() => new(
        new PlayerStats(Health, MaxHealth, Mana, MaxMana),
        Inventory.AsReadOnly(),
        CurrentSceneId,
        WorldFlags.AsReadOnly(),
        NpcRelations.AsReadOnly());
}
