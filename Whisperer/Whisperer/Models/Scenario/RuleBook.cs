namespace Whisperer.Models.Scenario;

public record RuleBook(
    int HealthFloor,
    int HealthCeiling,
    int InventoryLimit,
    IReadOnlyList<string> KnownItemIds,
    IReadOnlyList<string> KnownNpcIds);
