using Whisperer.Models.Audio;

namespace Whisperer.Abstractions;

public record TranscriptionResult(
    string Text,
    double Confidence,
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt);

public interface ISpeechTranscriber
{
    Task<TranscriptionResult> TranscribeAsync(AudioBuffer audio, CancellationToken ct = default);
}
