using Whisperer.Abstractions;
using Whisperer.Models.Agent;

namespace Whisperer.Services.Voice;

/// <summary>
/// Zero-latency TTS using the OS built-in speech engine (no network round-trip).
/// Used exclusively by DeterministicAgent to establish the true latency floor.
/// Emotion/intensity are ignored — the OS engine has no voice-style parameters.
/// T4 and T5 are recorded just before the system call; they differ from ElevenLabs
/// semantics (no streaming buffer), but still bound the measurable TTS contribution.
/// </summary>
public class BuiltInSynthesizer : ISpeechSynthesizer
{
    // Cached on first use; GetLocalesAsync() can be slow.
    private Locale? _polishLocale;
    private bool _localeCached;

    public async Task<(DateTimeOffset T4, DateTimeOffset T5)> SpeakAsync(
        string text, EmotionTag emotion, float intensity, CancellationToken ct = default)
    {
        var locale = await GetPolishLocaleAsync();

        var options = new SpeechOptions
        {
            Locale = locale,
            Volume = 1.0f,
            Pitch = 1.0f
        };

        // For built-in TTS there is no streaming buffer, so T4≈T5≈speech start.
        var t4 = DateTimeOffset.UtcNow;
        var t5 = t4;

        await TextToSpeech.Default.SpeakAsync(text, options, ct);

        return (t4, t5);
    }

    private async Task<Locale?> GetPolishLocaleAsync()
    {
        if (_localeCached) return _polishLocale;

        try
        {
            var locales = await TextToSpeech.Default.GetLocalesAsync();
            _polishLocale = locales.FirstOrDefault(l =>
                l.Language.StartsWith("pl", StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            // If locale enumeration fails, fall back to default (null = system default).
            _polishLocale = null;
        }

        _localeCached = true;
        return _polishLocale;
    }
}
