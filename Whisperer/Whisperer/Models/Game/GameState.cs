namespace Whisperer.Models.Game;

public record GameState(
    PlayerStats Player,
    IReadOnlyList<InventoryItem> Inventory,
    string CurrentSceneId,
    IReadOnlyDictionary<string, bool> WorldFlags,
    IReadOnlyDictionary<string, int> NpcRelations);
