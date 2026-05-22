using System.Text.RegularExpressions;
using Whisperer.Abstractions;

namespace Whisperer.Services.Safety;

public partial class TranscriptionQualityGuard : ISafetyNetGuard
{
    public string GuardName => "TranscriptionQuality";

    public Task<GuardResult> EvaluateAsync(TranscriptionResult transcription)
    {
        var text = transcription.Text;

        if (NoiseMarkerPattern().IsMatch(text))
            return Task.FromResult(GuardResult.Fail("Audio noise marker detected"));

        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i <= words.Length - 3; i++)
        {
            if (words[i].Equals(words[i + 1], StringComparison.OrdinalIgnoreCase) &&
                words[i].Equals(words[i + 2], StringComparison.OrdinalIgnoreCase))
                return Task.FromResult(GuardResult.Fail("Excessive word repetition detected"));
        }

        return Task.FromResult(GuardResult.Pass);
    }

    [GeneratedRegex(@"\[BLANK_AUDIO\]|\(inaudible\)|\[inaudible\]|\(noise\)", RegexOptions.IgnoreCase)]
    private static partial Regex NoiseMarkerPattern();
}
