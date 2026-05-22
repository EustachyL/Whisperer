using Whisperer.Models.Game;

namespace Whisperer.Models.Agent;

public record AgentObservation(
    string SessionId,
    int TurnId,
    string Transcription,
    IntentResult Intent,
    GameState CurrentState,
    DateTimeOffset ObservedAt);
