using Whisperer.Abstractions;
using Whisperer.Models.Telemetry;

namespace Whisperer.Services.Telemetry;

public class CsvTelemetryLogger : ITelemetryLogger, IAsyncDisposable
{
    private readonly string _filePath;
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private StreamWriter? _writer;

    public CsvTelemetryLogger()
    {
        var fileName = $"telemetry_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";
        _filePath = Path.Combine(FileSystem.AppDataDirectory, fileName);
    }

    public void LogTimestamp(string eventName, int turnId, string agentId, DateTimeOffset timestamp)
    {
        _ = WriteLineAsync($"TIMESTAMP,{turnId},{agentId},{eventName},{timestamp:O}");
    }

    public void LogTurn(TurnTimestamps t)
    {
        var line = string.Join(',',
            "TURN",
            t.SessionId,
            t.TurnId,
            t.AgentId,
            t.IntentActionId,
            t.IsUnknownIntent,
            t.NarrativeLength,
            t.T0_SpeechDetected.ToUnixTimeMilliseconds(),
            t.T1_TranscriptionStart.ToUnixTimeMilliseconds(),
            t.T2_TranscriptionEnd.ToUnixTimeMilliseconds(),
            t.T3_FirstToken.ToUnixTimeMilliseconds(),
            t.T4_TtsStart.ToUnixTimeMilliseconds(),
            t.T5_AudioPlaybackStart.ToUnixTimeMilliseconds(),
            (t.T2_TranscriptionEnd - t.T1_TranscriptionStart).TotalMilliseconds,
            (t.T3_FirstToken - t.T2_TranscriptionEnd).TotalMilliseconds,
            (t.T5_AudioPlaybackStart - t.T0_SpeechDetected).TotalMilliseconds);

        _ = WriteLineAsync(line);
    }

    public void LogViolation(string violationType, int turnId, string agentId, string detail)
    {
        _ = WriteLineAsync($"VIOLATION,{turnId},{agentId},{violationType},{detail}");
    }

    public async Task FlushAsync()
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_writer is not null)
                await _writer.FlushAsync();
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public string FilePath => _filePath;

    private async Task WriteLineAsync(string line)
    {
        await _semaphore.WaitAsync();
        try
        {
            _writer ??= new StreamWriter(_filePath, append: true) { AutoFlush = false };
            await _writer.WriteLineAsync(line);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_writer is not null)
        {
            await _writer.FlushAsync();
            await _writer.DisposeAsync();
        }
        _semaphore.Dispose();
    }
}
