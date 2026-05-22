using Whisperer.Models.Telemetry;

namespace Whisperer.Abstractions;

public interface ITelemetryLogger
{
    void LogTimestamp(string eventName, int turnId, string agentId, DateTimeOffset timestamp);
    void LogTurn(TurnTimestamps timestamps);
    void LogViolation(string violationType, int turnId, string agentId, string detail);
    Task FlushAsync();
}
