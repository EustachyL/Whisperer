using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Plugin.Maui.Audio;
using Whisperer.Abstractions;
using Whisperer.Models.Agent;

namespace Whisperer.Services.Voice;

public class ElevenLabsSynthesizer : ISpeechSynthesizer
{
    private readonly HttpClient _httpClient;
    private readonly IAudioManager _audioManager;

    // Minimum bytes buffered before playback starts (32 KB ≈ ~2 s of 128 kbps MP3)
    private const int BufferThresholdBytes = 32 * 1024;

    private static readonly Dictionary<EmotionTag, (float stability, float similarityBoost, float style)> _emotionMap = new()
    {
        [EmotionTag.Neutral]  = (0.75f, 0.75f, 0.0f),
        [EmotionTag.Fear]     = (0.30f, 0.85f, 0.8f),
        [EmotionTag.Anger]    = (0.20f, 0.90f, 1.0f),
        [EmotionTag.Sadness]  = (0.65f, 0.70f, 0.6f),
        [EmotionTag.Suspense] = (0.40f, 0.85f, 0.7f),
        [EmotionTag.Joy]      = (0.55f, 0.80f, 0.5f),
        [EmotionTag.Triumph]  = (0.25f, 0.85f, 0.9f),
    };

    public ElevenLabsSynthesizer(HttpClient httpClient, IAudioManager audioManager)
    {
        _httpClient = httpClient;
        _httpClient.BaseAddress = new Uri("https://api.elevenlabs.io/");
        _httpClient.DefaultRequestHeaders.Add("xi-api-key", AppConfiguration.ElevenLabsApiKey);
        _audioManager = audioManager;
    }

    /// <inheritdoc/>
    public async Task<(DateTimeOffset T4, DateTimeOffset T5)> SpeakAsync(
        string text, EmotionTag emotion, float intensity, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(AppConfiguration.ElevenLabsApiKey))
        {
            // Fallback to built-in TTS when no API key is configured.
            var fallbackT = DateTimeOffset.UtcNow;
            await TextToSpeech.Default.SpeakAsync(text, cancelToken: ct);
            return (fallbackT, fallbackT);
        }

        var (stability, similarityBoost, style) = _emotionMap.TryGetValue(emotion, out var p)
            ? p : _emotionMap[EmotionTag.Neutral];

        // Scale style by intensity
        style *= intensity;

        var payload = new
        {
            text,
            model_id = "eleven_multilingual_v2",
            voice_settings = new
            {
                stability,
                similarity_boost = similarityBoost,
                style,
                use_speaker_boost = true
            }
        };

        var json = JsonSerializer.Serialize(payload);

        // Use /stream endpoint so the response arrives as chunked transfer encoding
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"v1/text-to-speech/{AppConfiguration.ElevenLabsVoiceId}/stream");
        request.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("audio/mpeg"));

        // ResponseHeadersRead means we can start reading the body before it's fully received
        using var response = await _httpClient.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        // --- Streaming read with T4 / T5 separation ---
        // T4 = moment the first audio bytes arrive from the API
        // T5 = moment playback starts (buffer threshold reached)
        //
        // TODO: Implement true concurrent streaming playback when Plugin.Maui.Audio
        //       exposes an IRandomAccessStream / pipe-based player interface.
        //       Current approach: buffer until threshold → record T5 → download rest → play.

        var t4 = DateTimeOffset.UtcNow; // will be updated on first read
        bool firstRead = true;

        using var audioStream = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new MemoryStream();
        var chunk = new byte[4096];
        int bytesRead;

        // Phase 1 – read until the playback-threshold is reached
        while ((bytesRead = await audioStream.ReadAsync(chunk, ct)) > 0)
        {
            if (firstRead)
            {
                t4 = DateTimeOffset.UtcNow; // first bytes received from API
                firstRead = false;
            }
            await buffer.WriteAsync(chunk.AsMemory(0, bytesRead), ct);
            if (buffer.Length >= BufferThresholdBytes)
                break;
        }

        // Phase 2 – drain the remainder of the stream into the same buffer
        while ((bytesRead = await audioStream.ReadAsync(chunk, ct)) > 0)
            await buffer.WriteAsync(chunk.AsMemory(0, bytesRead), ct);

        // T5 – we now have enough data to start playback
        buffer.Position = 0;
        var t5 = DateTimeOffset.UtcNow;

        var player = _audioManager.CreatePlayer(buffer);
        player.Play();

        // Wait for playback to complete. On Windows the audio output pipeline has a
        // short startup lag – IsPlaying can be false for ~100-200 ms immediately after
        // Play(), which would exit the loop before any audio is heard. The initial delay
        // ensures we enter the loop only after the player has actually started.
        await Task.Delay(200, ct);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(60);
        while (player.IsPlaying && DateTimeOffset.UtcNow < deadline)
            await Task.Delay(100, ct);

        return (t4, t5);
    }
}
