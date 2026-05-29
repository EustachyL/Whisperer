using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Whisperer.Abstractions;
using Whisperer.Agents.Plugins;
using Whisperer.GameEngine;
using Whisperer.Models.Agent;
using Whisperer.Models.Game;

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

    private const int MaxTokens = 600;

    public string AgentId => "cognitive";

    public CognitiveAgent(
        IGameStateEngine engine,
        IScenarioLoader loader,
        FallbackHandler fallback,
        ITelemetryLogger telemetry)
    {
        _engine = engine;
        _loader = loader;
        _fallback = fallback;
        _telemetry = telemetry;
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

            // Build a fresh kernel per turn so the plugin carries the correct turnId
            var kernel = BuildKernel(obs.SessionId, obs.TurnId);

            var systemPrompt = BuildSystemPrompt(obs, scene, sceneAction);
            var narrative = await InvokeWithFunctionCallingAsync(kernel, systemPrompt, obs.Transcription, ct);

            var emotion = sceneAction?.AmbientEmotion ?? scene.AmbientEmotion;
            var intensity = sceneAction?.AmbientIntensity ?? scene.AmbientIntensity;

            // FC WRITE tools handle all state changes; return empty StateCommands so
            // OodaOrchestrator does not double-apply consequences via DSL parsing.
            return new AgentAction(narrative, emotion, intensity, Array.Empty<GameStateCommand>());
        }
        catch
        {
            return _fallback.GetErrorFallback();
        }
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
