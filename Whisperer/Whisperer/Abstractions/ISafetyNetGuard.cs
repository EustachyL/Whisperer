using Whisperer.Abstractions;

namespace Whisperer.Abstractions;

public record GuardResult(bool Passed, string? FailReason = null)
{
    public static GuardResult Pass => new(true);
    public static GuardResult Fail(string reason) => new(false, reason);
}

public interface ISafetyNetGuard
{
    string GuardName { get; }
    Task<GuardResult> EvaluateAsync(TranscriptionResult transcription);
}
