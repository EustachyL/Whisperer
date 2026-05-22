using Whisperer.Models.Agent;

namespace Whisperer.Abstractions;

public interface ISpeechSynthesizer
{
    Task SpeakAsync(string text, EmotionTag emotion, float intensity, CancellationToken ct = default);
}
