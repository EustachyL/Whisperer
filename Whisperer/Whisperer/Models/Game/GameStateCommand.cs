namespace Whisperer.Models.Game;

public abstract record GameStateCommand;
public record ModifyHealthCommand(int Delta) : GameStateCommand;
public record ModifyManaCommand(int Delta) : GameStateCommand;
public record AddInventoryCommand(string ItemId) : GameStateCommand;
public record RemoveInventoryCommand(string ItemId) : GameStateCommand;
public record SetWorldFlagCommand(string Key, bool Value) : GameStateCommand;
public record TransitionSceneCommand(string SceneId) : GameStateCommand;
public record ModifyNpcRelationCommand(string NpcId, int Delta) : GameStateCommand;
