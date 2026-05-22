using Whisperer.Abstractions;

namespace Whisperer.Services.Safety;

public class ConfidenceThresholdGuard : ISafetyNetGuard
{
    private const double MinConfidence = 0.5;

    public string GuardName => "ConfidenceThreshold";

    public Task<GuardResult> EvaluateAsync(TranscriptionResult transcription)
    {
        return Task.FromResult(transcription.Confidence >= MinConfidence
            ? GuardResult.Pass
            : GuardResult.Fail($"Low confidence: {transcription.Confidence:F2}"));
    }
}
