using Whisperer.Abstractions;

namespace Whisperer.Services.Safety;

public class MinLengthGuard : ISafetyNetGuard
{
    private const int MinWordCount = 2;

    public string GuardName => "MinLength";

    public Task<GuardResult> EvaluateAsync(TranscriptionResult transcription)
    {
        var wordCount = transcription.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        return Task.FromResult(wordCount >= MinWordCount
            ? GuardResult.Pass
            : GuardResult.Fail($"Transcription too short: {wordCount} word(s)"));
    }
}
