using Whisperer.Models.Game;
using Whisperer.Models.Scenario;

namespace Whisperer.Abstractions;

public interface IGameStateEngine
{
    event EventHandler? StateChanged;

    // Read
    GameState GetCurrentState();
    PlayerStats GetPlayerStats();
    IReadOnlyList<InventoryItem> GetInventory();
    ItemDefinition? GetItemProperties(string itemId);
    NpcDefinition? GetNpcProperties(string npcId);
    bool GetWorldFlag(string key);
    IReadOnlyList<string> GetAvailableExits();

    // Write (all validated against RuleBook)
    Task<CommandResult> ExecuteCommandAsync(GameStateCommand command, int turnId = 0);
    Task<CommandResult> ExecuteCommandsAsync(IEnumerable<GameStateCommand> commands, int turnId = 0);

    // Initialization
    Task InitializeAsync();
}
