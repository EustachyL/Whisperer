using Plugin.Maui.Audio;
using Whisperer.Abstractions;
using Whisperer.Models.Audio;

namespace Whisperer.Services.Voice;

/// <summary>
/// Push-to-talk VAD. Recording is started/stopped explicitly by the UI.
/// T0 is set when recording stops (equivalent to VAD_END in the OODA pipeline).
/// </summary>
public class ManualVadService : IVoiceActivityDetector, IAsyncDisposable
{
    private readonly IAudioManager _audioManager;
    private IAudioRecorder? _recorder;
    private bool _isRecording;

    public event EventHandler<AudioBuffer>? SpeechDetected;

    public ManualVadService(IAudioManager audioManager)
    {
        _audioManager = audioManager;
    }

    public Task StartAsync(CancellationToken ct = default)
    {
        // No continuous listening in push-to-talk mode; ready state.
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        return Task.CompletedTask;
    }

    public async Task StartRecordingAsync()
    {
        if (_isRecording) return;
        _recorder = _audioManager.CreateRecorder();
        await _recorder.StartAsync();
        _isRecording = true;
    }

    public async Task StopRecordingAsync()
    {
        if (!_isRecording || _recorder is null) return;
        _isRecording = false;

        var t0 = DateTimeOffset.UtcNow;
        var audioSource = await _recorder.StopAsync();

        using var ms = new MemoryStream();
        using var stream = audioSource.GetAudioStream();
        await stream.CopyToAsync(ms);
        var data = ms.ToArray();

        if (data.Length > 0)
            SpeechDetected?.Invoke(this, new AudioBuffer(data, 16000, 1, t0));
    }

    public bool IsRecording => _isRecording;

    public async ValueTask DisposeAsync()
    {
        if (_isRecording && _recorder is not null)
            await _recorder.StopAsync();
    }
}
