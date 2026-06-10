using Whisperer.Models.Agent;

namespace Whisperer.Models.Scenario;

public record SceneAction(
    string ActionId,
    IReadOnlyList<string> TriggerKeywords,
    string NarrativeHint,
    string Consequence,
    EmotionTag AmbientEmotion,
    float AmbientIntensity,
    string DisplayLabel = "");
