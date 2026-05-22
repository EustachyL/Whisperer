namespace Whisperer.Models.Audio;

public record AudioBuffer(
    byte[] Data,
    int SampleRate,
    int Channels,
    DateTimeOffset CapturedAt);
