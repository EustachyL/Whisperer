using Whisperer.Models.Agent;

namespace Whisperer.Models.Scenario;

public record SceneDefinition(
    string SceneId,
    string DisplayName,
    string NarrativeSeed,
    EmotionTag AmbientEmotion,
    float AmbientIntensity,
    IReadOnlyList<SceneAction> AvailableActions,
    IReadOnlyList<string> AvailableExits);
