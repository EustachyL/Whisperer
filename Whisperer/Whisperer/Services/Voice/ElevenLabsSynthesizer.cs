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

    public async Task SpeakAsync(string text, EmotionTag emotion, float intensity, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(AppConfiguration.ElevenLabsApiKey))
        {
            // Fallback to built-in TTS when no API key is configured
            await TextToSpeech.Default.SpeakAsync(text, cancelToken: ct);
            return;
        }

        var (stability, similarityBoost, style) = _emotionMap.TryGetValue(emotion, out var p) ? p : _emotionMap[EmotionTag.Neutral];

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
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"v1/text-to-speech/{AppConfiguration.ElevenLabsVoiceId}");
        request.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("audio/mpeg"));

        var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        var audioBytes = await response.Content.ReadAsByteArrayAsync(ct);
        using var ms = new MemoryStream(audioBytes);
        var player = _audioManager.CreatePlayer(ms);
        player.Play();

        // Wait for playback to complete (with timeout to prevent indefinite hang on Windows)
        var deadline = DateTimeOffset.UtcNow.AddSeconds(60);
        while (player.IsPlaying && DateTimeOffset.UtcNow < deadline)
            await Task.Delay(100, ct);
    }
}
