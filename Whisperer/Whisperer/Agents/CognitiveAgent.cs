using System.Text;
using System.Text.Json;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Whisperer.Abstractions;
using Whisperer.Agents.Plugins;
using Whisperer.GameEngine;
using Whisperer.Models.Agent;
using Whisperer.Models.Game;
using Whisperer.Models.Scenario;

namespace Whisperer.Agents;

/// <summary>
/// Cognitive Game Master – Agent Kognitywny.
/// GPT-4o + Function Calling (BDI + ReAct, max 3 rundy).
/// Differentiator: handles unknown intents through improvisation within RuleBook bounds.
/// State changes are applied directly via FC WRITE tools; StateCommands is always empty.
/// A new Kernel (with per-turn plugin) is built on each ProcessObservation call so that
/// the injected turnId matches the current telemetry row.
/// </summary>
public class CognitiveAgent : IAgentBrain
{
    private readonly IGameStateEngine _engine;
    private readonly IScenarioLoader _loader;
    private readonly FallbackHandler _fallback;
    private readonly ITelemetryLogger _telemetry;
    private readonly HttpClient _httpClient;

    private const int MaxTokens = 600;

    // Minimum confidence (0–1) for the fuzzy LLM intent resolver to adopt a match.
    // Below this the utterance is treated as unknown and the agent improvises instead of
    // forcing every loosely-phrased command onto the nearest defined action.
    private const double FuzzyIntentThreshold = 0.6;

    public string AgentId => "cognitive";

    public CognitiveAgent(
        IGameStateEngine engine,
        IScenarioLoader loader,
        FallbackHandler fallback,
        ITelemetryLogger telemetry,
        IHttpClientFactory httpClientFactory)
    {
        _engine = engine;
        _loader = loader;
        _fallback = fallback;
        _telemetry = telemetry;
        _httpClient = httpClientFactory.CreateClient("openai");
    }

    public async Task<AgentAction> ProcessObservation(AgentObservation obs, CancellationToken ct = default)
    {
        var scene = await _loader.LoadSceneAsync(obs.CurrentState.CurrentSceneId);

        var sceneAction = obs.Intent.IsUnknown
            ? null
            : scene.AvailableActions.FirstOrDefault(a => a.ActionId == obs.Intent.ActionId);

        try
        {
            if (string.IsNullOrWhiteSpace(AppConfiguration.OpenAiApiKey))
            {
                // No API key: behave like DeterministicAgent
                if (sceneAction is null) return _fallback.GetUnknownIntentFallback(scene);
                var cmds = GameStateEngine.ParseConsequenceString(sceneAction.Consequence);
                return new AgentAction(
                    sceneAction.NarrativeHint,
                    sceneAction.AmbientEmotion,
                    sceneAction.AmbientIntensity,
                    cmds);
            }

            // Fuzzy intent resolution: when exact keyword matching missed, ask a lightweight
            // model to map the utterance to one of the scene's actions (above a confidence
            // threshold). Lets the agent recognise paraphrases like "pogadaj z karczmarzem"
            // → talk_innkeeper. Only runs on a keyword miss, so exact matches stay LLM-free.
            string? resolvedActionId = null;
            if (sceneAction is null)
            {
                var fuzzy = await ResolveFuzzyIntentAsync(obs.Transcription, scene, ct);
                if (fuzzy is not null)
                {
                    sceneAction = fuzzy;
                    resolvedActionId = fuzzy.ActionId;
                }
            }

            // Condition gate: if required flags are not met, treat as unknown so the LLM
            // improvises. The system prompt already contains world flags, so the model has
            // enough context to produce a coherent blocked-action response.
            if (sceneAction is not null)
            {
                var worldFlags = obs.CurrentState.WorldFlags.ToDictionary(f => f.Key, f => f.Value);
                if (!sceneAction.IsAvailableFor(worldFlags))
                {
                    sceneAction = null;
                    resolvedActionId = null;
                }
            }

            // Build a fresh kernel per turn so the plugin carries the correct turnId
            var kernel = BuildKernel(obs.SessionId, obs.TurnId);

            var systemPrompt = BuildSystemPrompt(obs, scene, sceneAction);
            var narrative = await InvokeWithFunctionCallingAsync(kernel, systemPrompt, obs.Transcription, ct);

            var emotion = sceneAction?.AmbientEmotion ?? scene.AmbientEmotion;
            var intensity = sceneAction?.AmbientIntensity ?? scene.AmbientIntensity;

            // FC WRITE tools handle all state changes; return empty StateCommands so
            // OodaOrchestrator does not double-apply consequences via DSL parsing.
            return new AgentAction(narrative, emotion, intensity, Array.Empty<GameStateCommand>(), resolvedActionId);
        }
        catch
        {
            return _fallback.GetErrorFallback();
        }
    }

    /// <summary>
    /// Lightweight LLM intent resolver used only when keyword matching missed.
    /// Maps the player's utterance to one of the scene's actions, returning the action only
    /// when the model's confidence clears <see cref="FuzzyIntentThreshold"/>. Designed to be
    /// cheap: gpt-4o-mini, temperature 0, JSON mode, ~30 output tokens, compact action menu.
    /// </summary>
    private async Task<SceneAction?> ResolveFuzzyIntentAsync(
        string transcription, SceneDefinition scene, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(transcription) || scene.AvailableActions.Count == 0)
            return null;

        // Compact menu: actionId + human label keeps the prompt small (efficiency).
        var menu = string.Join("\n", scene.AvailableActions.Select(a =>
            $"- {a.ActionId}: {(string.IsNullOrEmpty(a.DisplayLabel) ? a.ActionId : a.DisplayLabel)}"));

        var systemPrompt = $$"""
            Jesteś klasyfikatorem intencji w głosowej grze RPG.
            Dopasuj wypowiedź gracza do JEDNEJ z dostępnych akcji, ale TYLKO gdy znaczenie jest
            wyraźnie zbieżne (np. "pogadaj z karczmarzem" ≈ talk_innkeeper). Jeśli żadna akcja
            nie pasuje wyraźnie, zwróć "none" – nie zgaduj na siłę.
            Dostępne akcje:
            {{menu}}
            Odpowiedz WYŁĄCZNIE obiektem JSON: { "actionId": "<id albo none>", "confidence": <0.0-1.0> }
            """;

        try
        {
            var response = await CallOpenAiJsonAsync("gpt-4o-mini", systemPrompt, transcription, 30, ct);
            using var doc = JsonDocument.Parse(response);
            var root = doc.RootElement;

            var actionId = root.TryGetProperty("actionId", out var idProp) ? idProp.GetString() : null;
            var confidence = root.TryGetProperty("confidence", out var cProp) ? cProp.GetDouble() : 0.0;

            if (string.IsNullOrWhiteSpace(actionId) ||
                actionId.Equals("none", StringComparison.OrdinalIgnoreCase) ||
                confidence < FuzzyIntentThreshold)
                return null;

            return scene.AvailableActions.FirstOrDefault(a => a.ActionId == actionId);
        }
        catch
        {
            // Any failure (HTTP, parse) → treat as unknown and let the agent improvise.
            return null;
        }
    }

    private async Task<string> CallOpenAiJsonAsync(
        string model, string systemMessage, string userMessage, int maxTokens, CancellationToken ct)
    {
        var payload = new
        {
            model,
            max_tokens = maxTokens,
            temperature = 0,
            response_format = new { type = "json_object" },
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
            .GetString() ?? "{}";
    }

    /// <summary>
    /// Builds a lightweight Kernel with a per-turn GameEnginePlugin instance.
    /// No network I/O occurs here – the HTTP client is created lazily by SK.
    /// </summary>
    private Kernel BuildKernel(string sessionId, int turnId)
    {
        if (string.IsNullOrWhiteSpace(AppConfiguration.OpenAiApiKey))
            return Kernel.CreateBuilder().Build();

        var builder = Kernel.CreateBuilder();
        builder.AddOpenAIChatCompletion("gpt-4o", AppConfiguration.OpenAiApiKey);
        var kernel = builder.Build();
        kernel.Plugins.AddFromObject(
            new GameEnginePlugin(_engine, _telemetry, sessionId, turnId),
            "GameEngine");
        return kernel;
    }

    private string BuildSystemPrompt(
        AgentObservation obs,
        Models.Scenario.SceneDefinition scene,
        Models.Scenario.SceneAction? sceneAction)
    {
        var state = obs.CurrentState;
        var availableActionIds = string.Join(", ", scene.AvailableActions.Select(a => a.ActionId));
        var inventoryList = state.Inventory.Count > 0
            ? string.Join(", ", state.Inventory.Select(i => i.ItemId))
            : "pusty";
        var flagsList = state.WorldFlags.Count > 0
            ? string.Join(", ", state.WorldFlags.Select(f => $"{f.Key}={f.Value}"))
            : "brak";
        var consequenceHint = sceneAction is not null
            ? $"\nSugerowane konsekwencje (DSL): {sceneAction.Consequence}"
            : "";

        return $$"""
            [ROLA]
            Jesteś Mistrzem Gry w świecie dark fantasy Królestwo Arenveil.
            Jesteś INTERPRETATOREM, nie autorem – działasz wyłącznie w ramach dostarczonego kontekstu.
            Odpowiadaj ZAWSZE po polsku. Narracja: 40-80 słów, klimat dark fantasy.

            [RULEBOOK – OGRANICZENIA]
            - Zdrowie gracza: zakres [0, 100]
            - Pojemność ekwipunku: max 10 przedmiotów
            - Nie twórz postaci, lokacji ani przedmiotów spoza listy w kontekście
            - Przejście do innej sceny tylko przez dostępne wyjścia

            [STAN ŚWIATA – BELIEFS]
            Scena: {{scene.SceneId}} – {{scene.DisplayName}}
            Opis: {{scene.NarrativeSeed}}
            HP gracza: {{state.Player.Health}}/{{state.Player.MaxHealth}}
            Mana: {{state.Player.Mana}}/{{state.Player.MaxMana}}
            Ekwipunek: {{inventoryList}}
            Flagi świata: {{flagsList}}

            [DESIRES – CELE SCENY]
            Dostępne akcje: {{availableActionIds}}
            Dostępne wyjścia: {{string.Join(", ", scene.AvailableActions.Where(a => a.Consequence.Contains("transition")).Select(a => a.ActionId))}}
            Dopasowana akcja: {{sceneAction?.ActionId ?? "BRAK – akcja nieprzewidziana, improwizuj w granicach świata"}}{{consequenceHint}}

            [ZADANIE]
            1. Przeanalizuj intencję gracza używając narzędzi READ jeśli potrzeba.
            2. Zastosuj zmiany stanu świata używając narzędzi WRITE (ModifyPlayerHealth, AddItemToInventory,
               RemoveItemFromInventory, SetWorldFlag, TransitionToScene, ModifyNpcRelation itp.)
               zgodnie z sugerowanymi konsekwencjami lub własną oceną sytuacji.
            3. Jeśli akcja jest znana – narruj jej konsekwencje (40-80 słów).
            4. Jeśli akcja jest nieznana – improwizuj narrację logicznie spójną ze stanem świata.
            5. NIE twórz postaci, lokacji ani przedmiotów spoza kontekstu.
            6. Zwróć WYŁĄCZNIE tekst narracji, bez wyjaśnień meta ani znaczników.
            """;
    }

    private async Task<string> InvokeWithFunctionCallingAsync(
        Kernel kernel, string systemPrompt, string userMessage, CancellationToken ct)
    {
#pragma warning disable SKEXP0001
        var settings = new OpenAIPromptExecutionSettings
        {
            MaxTokens = MaxTokens,
            FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
        };
#pragma warning restore SKEXP0001

        var chatService = kernel.GetRequiredService<IChatCompletionService>();
        var history = new ChatHistory(systemPrompt);
        history.AddUserMessage(userMessage);

        var result = await chatService.GetChatMessageContentsAsync(history, settings, kernel, ct);

        // Return last assistant message; fall back to error fallback text if SK returned nothing
        return result.LastOrDefault()?.Content
               ?? _fallback.GetErrorFallback().NarrativeText;
    }
}
