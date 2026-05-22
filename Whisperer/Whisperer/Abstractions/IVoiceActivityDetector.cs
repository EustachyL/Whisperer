using Whisperer.Models.Audio;

namespace Whisperer.Abstractions;

public interface IVoiceActivityDetector
{
    event EventHandler<AudioBuffer>? SpeechDetected;
    Task StartAsync(CancellationToken ct = default);
    Task StopAsync();
}
