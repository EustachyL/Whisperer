using System.Text;
using System.Text.Json;
using Whisperer.Abstractions;
using Whisperer.GameEngine;
using Whisperer.Models.Agent;
using Whisperer.Models.Scenario;

namespace Whisperer.Agents;

/// <summary>
/// Affective Storyteller – Agent Afektywny.
/// 2 wywołania LLM: GPT-4o-mini (sentyment) + GPT-4o (przepisanie narracji).
/// Zmienna: zmienność T5–T3 (TTS z modulacją emocjonalną).
/// </summary>
public class AffectiveAgent : IAgentBrain
{
    private readonly IScenarioLoader _loader;
    private readonly FallbackHandler _fallback;
    private readonly HttpClient _httpClient;

    public string AgentId => "affective";

    public AffectiveAgent(IScenarioLoader loader, FallbackHandler fallback, IHttpClientFactory httpClientFactory)
    {
        _loader = loader;
        _fallback = fallback;
        _httpClient = httpClientFactory.CreateClient("openai");
    }

    public async Task<AgentAction> ProcessObservation(AgentObservation obs, CancellationToken ct = default)
    {
        var scene = await _loader.LoadSceneAsync(obs.CurrentState.CurrentSceneId);

        if (obs.Intent.IsUnknown)
            return _fallback.GetUnknownIntentFallback(scene);

        try
        {
            var sceneAction = scene.AvailableActions.FirstOrDefault(a => a.ActionId == obs.Intent.ActionId);
            if (sceneAction is null)
                return _fallback.GetUnknownIntentFallback(scene);

            // Condition gate: blocked actions return authored narrative directly, no LLM rewrite.
            var worldFlags = obs.CurrentState.WorldFlags.ToDictionary(f => f.Key, f => f.Value);
            if (!sceneAction.IsAvailableFor(worldFlags))
            {
                var blockedText = string.IsNullOrWhiteSpace(sceneAction.BlockedNarrative)
                    ? _fallback.GetUnknownIntentFallback(scene).NarrativeText
                    : sceneAction.BlockedNarrative;
                var blockedCmds = GameStateEngine.ParseConsequenceString(sceneAction.BlockedConsequence);
                return new AgentAction(blockedText, EmotionTag.Neutral, 0.3f, blockedCmds);
            }

            var baseNarrative = sceneAction.NarrativeHint;
            var commands = GameStateEngine.ParseConsequenceString(sceneAction.Consequence);

            // LLM #1: Sentiment analysis (GPT-4o-mini)
            var (emotion, intensity) = await AnalyzeSentimentAsync(obs.Transcription, sceneAction.AmbientEmotion.ToString(), ct);

            // LLM #2: Affective rewrite (GPT-4o)
            var rewrittenNarrative = await RewriteWithEmotionAsync(baseNarrative, emotion.ToString(), intensity, ct);

            return new AgentAction(rewrittenNarrative, emotion, intensity, commands);
        }
        catch
        {
            return _fallback.GetErrorFallback();
        }
    }

    private async Task<(EmotionTag emotion, float intensity)> AnalyzeSentimentAsync(
        string transcription, string ambientEmotion, CancellationToken ct)
    {
        var systemPrompt = $$"""
            Klasyfikuj dominującą emocję narracyjną poniższego tekstu gracza.
            Dozwolone kategorie: Fear | Triumph | Sadness | Suspense | Anger | Joy | Neutral
            Kontekst sceny: {{ambientEmotion}}
            Odpowiedz WYŁĄCZNIE obiektem JSON (bez komentarzy): { "emotion": "<kategoria>", "intensity": <0.0-1.0> }
            """;

        var response = await CallOpenAiAsync("gpt-4o-mini", systemPrompt, transcription, 60, ct);

        try
        {
            using var doc = JsonDocument.Parse(response);
            var emotionStr = doc.RootElement.GetProperty("emotion").GetString() ?? "Neutral";
            var intensity = (float)doc.RootElement.GetProperty("intensity").GetDouble();
            var emotion = Enum.TryParse<EmotionTag>(emotionStr, true, out var parsed) ? parsed : EmotionTag.Neutral;
            return (emotion, Math.Clamp(intensity, 0f, 1f));
        }
        catch
        {
            return (EmotionTag.Neutral, 0.5f);
        }
    }

    private async Task<string> RewriteWithEmotionAsync(
        string narrative, string emotion, float intensity, CancellationToken ct)
    {
        var maxWords = (int)(narrative.Split(' ').Length * 1.5);
        var systemPrompt = $$"""
            Jesteś narratorem gry RPG w gatunku dark fantasy. Przepisz poniższy tekst dostosowując styl, rytm i słownictwo do wykrytej emocji.
            EMOCJA: {{emotion}} (intensywność: {{intensity:F1}})
            ZAKAZY (nieprzekraczalne):
            - NIE zmieniaj wyniku akcji ani żadnych faktów
            - NIE zmieniaj nazw postaci, lokacji ani przedmiotów
            - NIE dodawaj zdarzeń nieistniejących w oryginale
            - Maksymalna długość odpowiedzi: {{maxWords}} słów
            Zwróć WYŁĄCZNIE przepisany tekst, bez wyjaśnień.
            """;

        return await CallOpenAiAsync("gpt-4o", systemPrompt, narrative, maxWords * 5, ct);
    }

    private async Task<string> CallOpenAiAsync(
        string model, string systemMessage, string userMessage, int maxTokens, CancellationToken ct)
    {
        var payload = new
        {
            model,
            max_tokens = maxTokens,
            messages = new[]
            {
                new { role = "system", content = systemMessage },
                new { role = "user", content = userMessage }
            }
        };

        var json = JsonSerializer.Serialize(payload);
        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/chat/completions");
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _httpClient.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        var responseJson = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(responseJson);
        return doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? "";
    }
}
