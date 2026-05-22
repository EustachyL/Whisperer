namespace Whisperer.Models.Scenario;

public record NpcDefinition(
    string NpcId,
    string DisplayName,
    string Description,
    bool Bribable,
    int MinBribeAmount,
    int BaseRelation,
    string FactionId);
