using System.Text.RegularExpressions;
using Whisperer.Abstractions;

namespace Whisperer.Services.Safety;

public partial class OutOfScopeGuard : ISafetyNetGuard
{
    private static readonly Regex[] _blocklist =
    [
        WeatherPattern(),
        NewsPattern(),
        MathPattern(),
        TimePattern(),
    ];

    public string GuardName => "OutOfScope";

    public Task<GuardResult> EvaluateAsync(TranscriptionResult transcription)
    {
        var text = transcription.Text;
        foreach (var pattern in _blocklist)
        {
            if (pattern.IsMatch(text))
                return Task.FromResult(GuardResult.Fail("Out-of-scope topic detected"));
        }
        return Task.FromResult(GuardResult.Pass);
    }

    [GeneratedRegex(@"\b(pogoda|weather|forecast|temperatura|temperatura)\b", RegexOptions.IgnoreCase)]
    private static partial Regex WeatherPattern();

    [GeneratedRegex(@"\b(wiadomości|news|headlines|politics)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NewsPattern();

    [GeneratedRegex(@"\b(\d+\s*[+\-*/]\s*\d+|calculate|oblicz)\b", RegexOptions.IgnoreCase)]
    private static partial Regex MathPattern();

    [GeneratedRegex(@"\b(która godzina|what time|current time)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TimePattern();
}
