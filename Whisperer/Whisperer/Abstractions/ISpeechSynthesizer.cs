using Whisperer.Models.Agent;

namespace Whisperer.Abstractions;

public interface ISpeechSynthesizer
{
    /// <summary>
    /// Synthesises and plays speech.
    /// Returns (T4, T5) where T4 = first audio bytes received and T5 = playback started.
    /// </summary>
    Task<(DateTimeOffset T4, DateTimeOffset T5)> SpeakAsync(
        string text, EmotionTag emotion, float intensity, CancellationToken ct = default);
}
