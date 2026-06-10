using Whisperer.Models.Game;

namespace Whisperer.Models.Agent;

public record AgentAction(
    string NarrativeText,
    EmotionTag Emotion,
    float EmotionIntensity,
    IReadOnlyList<GameStateCommand> StateCommands,
    // Set by an agent when it resolved the intent itself (beyond exact keyword matching),
    // e.g. CognitiveAgent's fuzzy LLM intent resolver. Null = use the keyword-matcher
    // result. OodaOrchestrator prefers this value when logging IntentActionId / IsUnknown
    // so research metrics (e.g. Unknown Intent Rate) reflect what the agent actually did.
    string? ResolvedActionId = null)
{
    public static AgentAction Fallback(string text, EmotionTag emotion = EmotionTag.Neutral) =>
        new(text, emotion, 0.3f, Array.Empty<GameStateCommand>());
}
