namespace Whisperer.Models.Agent;

public record IntentResult(
    string ActionId,
    double Confidence,
    bool IsUnknown)
{
    public static IntentResult Unknown => new("unknown", 0.0, true);
}
