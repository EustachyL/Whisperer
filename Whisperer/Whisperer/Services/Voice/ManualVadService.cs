using Plugin.Maui.Audio;
using Whisperer.Abstractions;
using Whisperer.Models.Audio;

namespace Whisperer.Services.Voice;

/// <summary>
/// Push-to-talk VAD. Recording is started/stopped explicitly by the UI.
/// T0 is set when recording stops (equivalent to VAD_END in the OODA pipeline).
/// Works on Android, iOS and Windows.
/// </summary>
public class ManualVadService : IVoiceActivityDetector, IAsyncDisposable
{
    private readonly IAudioManager _audioManager;
    private IAudioRecorder? _recorder;
    private bool _isRecording;

    public event EventHandler<AudioBuffer>? SpeechDetected;
    public event EventHandler<string>? RecordingError;

    public ManualVadService(IAudioManager audioManager)
    {
        _audioManager = audioManager;
    }

    public Task StartAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task StopAsync() => Task.CompletedTask;

    public async Task StartRecordingAsync()
    {
        if (_isRecording) return;

        try
        {
            _recorder = _audioManager.CreateRecorder();
            await _recorder.StartAsync();
            _isRecording = true;
        }
        catch (Exception ex)
        {
            _isRecording = false;
            RecordingError?.Invoke(this, $"Nie można uruchomić mikrofonu: {ex.Message}");
        }
    }

    public async Task StopRecordingAsync()
    {
        if (!_isRecording || _recorder is null) return;
        _isRecording = false;

        var t0 = DateTimeOffset.UtcNow;

        try
        {
            var audioSource = await _recorder.StopAsync();
            using var ms = new MemoryStream();
            using var stream = audioSource.GetAudioStream();
            await stream.CopyToAsync(ms);
            var data = ms.ToArray();

            if (data.Length > 44) // WAV header is 44 bytes; skip empty recordings
                SpeechDetected?.Invoke(this, new AudioBuffer(data, 16000, 1, t0));
            else
                RecordingError?.Invoke(this, "Nagranie jest puste. Sprawdź mikrofon.");
        }
        catch (Exception ex)
        {
            RecordingError?.Invoke(this, $"Błąd odczytu nagrania: {ex.Message}");
        }
    }

    public bool IsRecording => _isRecording;

    public async ValueTask DisposeAsync()
    {
        if (_isRecording && _recorder is not null)
        {
            try { await _recorder.StopAsync(); }
            catch { /* ignore on dispose */ }
        }
    }
}
