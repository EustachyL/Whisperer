using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Whisperer.Abstractions;
using Whisperer.Agents.Plugins;
using Whisperer.GameEngine;
using Whisperer.Models.Agent;

namespace Whisperer.Agents;

/// <summary>
/// Cognitive Game Master – Agent Kognitywny.
/// GPT-4o + Function Calling (BDI + ReAct, max 3 rundy).
/// Differentiator: obsługa unknown intent przez improwizację w granicach RuleBooka.
/// </summary>
public class CognitiveAgent : IAgentBrain
{
    private readonly IGameStateEngine _engine;
    private readonly IScenarioLoader _loader;
    private readonly FallbackHandler _fallback;
    private readonly Kernel _kernel;

    private const int MaxTokens = 600;

    public string AgentId => "cognitive";

    public CognitiveAgent(IGameStateEngine engine, IScenarioLoader loader, FallbackHandler fallback)
    {
        _engine = engine;
        _loader = loader;
        _fallback = fallback;
        _kernel = BuildKernel();
    }

    private Kernel BuildKernel()
    {
        if (string.IsNullOrWhiteSpace(AppConfiguration.OpenAiApiKey))
            return Kernel.CreateBuilder().Build();

        var builder = Kernel.CreateBuilder();
        builder.AddOpenAIChatCompletion("gpt-4o", AppConfiguration.OpenAiApiKey);
        var kernel = builder.Build();
        kernel.Plugins.AddFromObject(new GameEnginePlugin(_engine), "GameEngine");
        return kernel;
    }

    public async Task<AgentAction> ProcessObservation(AgentObservation obs, CancellationToken ct = default)
    {
        var scene = await _loader.LoadSceneAsync(obs.CurrentState.CurrentSceneId);

        // For known intents, same consequence logic as Deterministic + LLM narrative generation
        var sceneAction = obs.Intent.IsUnknown
            ? null
            : scene.AvailableActions.FirstOrDefault(a => a.ActionId == obs.Intent.ActionId);

        try
        {
            if (string.IsNullOrWhiteSpace(AppConfiguration.OpenAiApiKey))
            {
                // Fallback when no API key: behave like Deterministic
                if (sceneAction is null) return _fallback.GetUnknownIntentFallback(scene);
                var cmds = GameStateEngine.ParseConsequenceString(sceneAction.Consequence);
                return new AgentAction(sceneAction.NarrativeHint, sceneAction.AmbientEmotion, sceneAction.AmbientIntensity, cmds);
            }

            var systemPrompt = BuildSystemPrompt(obs, scene, sceneAction?.ActionId);
            var narrative = await InvokeWithFunctionCallingAsync(systemPrompt, obs.Transcription, ct);

            // Use scene action consequences if intent is known; otherwise empty (LLM improvised, no state change)
            var commands = sceneAction is not null
                ? GameStateEngine.ParseConsequenceString(sceneAction.Consequence)
                : [];

            var emotion = sceneAction?.AmbientEmotion ?? scene.AmbientEmotion;
            var intensity = sceneAction?.AmbientIntensity ?? scene.AmbientIntensity;

            return new AgentAction(narrative, emotion, intensity, commands);
        }
        catch
        {
            return _fallback.GetErrorFallback();
        }
    }

    private string BuildSystemPrompt(AgentObservation obs, Models.Scenario.SceneDefinition scene, string? matchedActionId)
    {
        var state = obs.CurrentState;
        var availableActionIds = string.Join(", ", scene.AvailableActions.Select(a => a.ActionId));

        return $"""
            [ROLA]
            Jesteś Mistrzem Gry w świecie dark fantasy Królestwo Arenveil.
            Jesteś INTERPRETATOREM, nie autorem – działasz wyłącznie w ramach dostarczonego kontekstu.
            Odpowiadaj ZAWSZE po polsku. Narracja: 40-80 słów, klimat dark fantasy.

            [STAN ŚWIATA – BELIEFS]
            Scena: {scene.SceneId} – {scene.DisplayName}
            Opis: {scene.NarrativeSeed}
            HP gracza: {state.Player.Health}/{state.Player.MaxHealth}
            Ekwipunek: {string.Join(", ", state.Inventory.Select(i => i.ItemId))}
            Flagi świata: {string.Join(", ", state.WorldFlags.Select(f => $"{f.Key}={f.Value}"))}

            [DESIRES – CELE SCENY]
            Dostępne akcje: {availableActionIds}
            Dopasowana akcja: {matchedActionId ?? "BRAK (akcja nieprzewidziana – improwizuj w granicach świata)"}

            [ZADANIE]
            1. Przeanalizuj intencję gracza używając dostępnych narzędzi jeśli potrzeba.
            2. Jeśli akcja jest znana – narruj jej konsekwencje.
            3. Jeśli akcja jest nieznana – improwizuj narrację logicznie spójną ze stanem świata.
            4. NIE twórz postaci, lokacji ani przedmiotów spoza kontekstu.
            5. Zwróć WYŁĄCZNIE tekst narracji, bez wyjaśnień meta.
            """;
    }

    private async Task<string> InvokeWithFunctionCallingAsync(
        string systemPrompt, string userMessage, CancellationToken ct)
    {
#pragma warning disable SKEXP0001
        var settings = new OpenAIPromptExecutionSettings
        {
            MaxTokens = MaxTokens,
            FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
        };
#pragma warning restore SKEXP0001

        var chatService = _kernel.GetRequiredService<IChatCompletionService>();
        var history = new ChatHistory(systemPrompt);
        history.AddUserMessage(userMessage);

        var result = await chatService.GetChatMessageContentsAsync(history, settings, _kernel, ct);
        return result.LastOrDefault()?.Content ?? _fallback.GetErrorFallback().NarrativeText;
    }
}
