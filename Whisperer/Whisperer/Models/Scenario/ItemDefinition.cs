namespace Whisperer.Models.Scenario;

public record ItemDefinition(
    string ItemId,
    string DisplayName,
    string Description,
    bool Bribable,
    int MinBribeAmount,
    int Weight);
