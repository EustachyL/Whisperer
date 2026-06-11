using Whisperer.Models.Agent;

namespace Whisperer.Models.Scenario;

public record SceneAction(
    string ActionId,
    IReadOnlyList<string> TriggerKeywords,
    string NarrativeHint,
    string Consequence,
    EmotionTag AmbientEmotion,
    float AmbientIntensity,
    string DisplayLabel = "",
    IReadOnlyDictionary<string, bool>? RequiredFlags = null,
    string BlockedNarrative = "",
    string BlockedConsequence = "")
{
    // Returns false when a required world flag isn't set — action should be blocked.
    public bool IsAvailableFor(IReadOnlyDictionary<string, bool> worldFlags)
    {
        if (RequiredFlags is null || RequiredFlags.Count == 0) return true;
        foreach (var (key, required) in RequiredFlags)
        {
            var actual = worldFlags.TryGetValue(key, out var v) ? v : false;
            if (actual != required) return false;
        }
        return true;
    }
}
