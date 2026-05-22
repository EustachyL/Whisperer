using Whisperer.Models.Game;

namespace Whisperer.Models.Agent;

public record AgentAction(
    string NarrativeText,
    EmotionTag Emotion,
    float EmotionIntensity,
    IReadOnlyList<GameStateCommand> StateCommands)
{
    public static AgentAction Fallback(string text, EmotionTag emotion = EmotionTag.Neutral) =>
        new(text, emotion, 0.3f, Array.Empty<GameStateCommand>());
}
