namespace Whisperer.Models.Telemetry;

public record TurnTimestamps(
    string SessionId,
    int TurnId,
    string AgentId,
    string IntentActionId,
    bool IsUnknownIntent,
    int NarrativeLength,
    DateTimeOffset T0_SpeechDetected,
    DateTimeOffset T1_TranscriptionStart,
    DateTimeOffset T2_TranscriptionEnd,
    DateTimeOffset T3_FirstToken,
    DateTimeOffset T4_TtsStart,
    DateTimeOffset T5_AudioPlaybackStart);
