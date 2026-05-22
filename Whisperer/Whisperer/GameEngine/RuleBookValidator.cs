using Whisperer.Models.Game;
using Whisperer.Models.Scenario;

namespace Whisperer.GameEngine;

public class RuleBookValidator
{
    private readonly RuleBook _ruleBook;

    public RuleBookValidator(RuleBook ruleBook)
    {
        _ruleBook = ruleBook;
    }

    public CommandResult Validate(GameStateMutable state, GameStateCommand command)
    {
        return command switch
        {
            ModifyHealthCommand c => ValidateHealth(state, c),
            ModifyManaCommand c => ValidateMana(state, c),
            AddInventoryCommand c => ValidateAddInventory(state, c),
            RemoveInventoryCommand c => ValidateRemoveInventory(state, c),
            SetWorldFlagCommand => CommandResult.Ok,
            TransitionSceneCommand => CommandResult.Ok,
            ModifyNpcRelationCommand => CommandResult.Ok,
            _ => CommandResult.Fail($"Unknown command type: {command.GetType().Name}")
        };
    }

    private CommandResult ValidateHealth(GameStateMutable state, ModifyHealthCommand c)
    {
        var newHealth = state.Health + c.Delta;
        if (newHealth < _ruleBook.HealthFloor || newHealth > _ruleBook.HealthCeiling)
            return CommandResult.Ok; // clamping is applied, not rejected
        return CommandResult.Ok;
    }

    private CommandResult ValidateMana(GameStateMutable state, ModifyManaCommand c)
    {
        return CommandResult.Ok; // mana is clamped on apply
    }

    private CommandResult ValidateAddInventory(GameStateMutable state, AddInventoryCommand c)
    {
        if (state.Inventory.Count >= _ruleBook.InventoryLimit)
            return CommandResult.Fail($"Inventory full (limit: {_ruleBook.InventoryLimit})");

        if (_ruleBook.KnownItemIds.Count > 0 && !_ruleBook.KnownItemIds.Contains(c.ItemId))
            return CommandResult.Fail($"Unknown item: {c.ItemId}");

        return CommandResult.Ok;
    }

    private CommandResult ValidateRemoveInventory(GameStateMutable state, RemoveInventoryCommand c)
    {
        if (!state.Inventory.Any(i => i.ItemId == c.ItemId))
            return CommandResult.Fail($"Item not in inventory: {c.ItemId}");

        return CommandResult.Ok;
    }
}
