using System.Net.Http.Headers;
using System.Text.Json;
using Whisperer.Abstractions;
using Whisperer.Models.Audio;

namespace Whisperer.Services.Voice;

public class WhisperTranscriber : ISpeechTranscriber
{
    private readonly HttpClient _httpClient;

    public WhisperTranscriber(HttpClient httpClient)
    {
        _httpClient = httpClient;
        _httpClient.BaseAddress = new Uri("https://api.openai.com/");
        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AppConfiguration.OpenAiApiKey);
    }

    public async Task<TranscriptionResult> TranscribeAsync(AudioBuffer audio, CancellationToken ct = default)
    {
        var t1 = DateTimeOffset.UtcNow;

        using var content = new MultipartFormDataContent();
        var audioContent = new ByteArrayContent(audio.Data);
        audioContent.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
        content.Add(audioContent, "file", "audio.wav");
        content.Add(new StringContent("whisper-1"), "model");
        content.Add(new StringContent("verbose_json"), "response_format");
        content.Add(new StringContent("pl"), "language");

        var response = await _httpClient.PostAsync("v1/audio/transcriptions", content, ct);
        response.EnsureSuccessStatusCode();

        var t2 = DateTimeOffset.UtcNow;
        var json = await response.Content.ReadAsStringAsync(ct);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var text = root.TryGetProperty("text", out var textProp) ? textProp.GetString() ?? "" : "";
        var confidence = CalculateConfidence(root);

        return new TranscriptionResult(text.Trim(), confidence, t1, t2);
    }

    private static double CalculateConfidence(JsonElement root)
    {
        // Whisper verbose_json contains avg_logprob per segment; convert to 0-1 confidence
        if (!root.TryGetProperty("segments", out var segments))
            return 0.8; // default if no segments

        double totalLogProb = 0;
        int count = 0;
        foreach (var segment in segments.EnumerateArray())
        {
            if (segment.TryGetProperty("avg_logprob", out var lp))
            {
                totalLogProb += lp.GetDouble();
                count++;
            }
        }

        if (count == 0) return 0.8;

        // avg_logprob is typically in range [-1, 0]; map to [0, 1]
        var avgLogProb = totalLogProb / count;
        return Math.Clamp(1.0 + avgLogProb, 0.0, 1.0);
    }
}
