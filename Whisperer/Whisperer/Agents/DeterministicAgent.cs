using Whisperer.Abstractions;
using Whisperer.GameEngine;
using Whisperer.Models.Agent;
using Whisperer.Models.Scenario;

namespace Whisperer.Agents;

/// <summary>
/// Linear Narrator – Agent Deterministyczny.
/// 0 wywołań LLM. Lookup O(1) w słowniku scen.
/// Latency Floor – minimalne możliwe opóźnienie systemu.
/// </summary>
public class DeterministicAgent : IAgentBrain
{
    private readonly IScenarioLoader _loader;
    private readonly FallbackHandler _fallback;

    public string AgentId => "deterministic";

    public DeterministicAgent(IScenarioLoader loader, FallbackHandler fallback)
    {
        _loader = loader;
        _fallback = fallback;
    }

    public async Task<AgentAction> ProcessObservation(AgentObservation obs, CancellationToken ct = default)
    {
        var scene = await _loader.LoadSceneAsync(obs.CurrentState.CurrentSceneId);

        if (obs.Intent.IsUnknown)
            return Neutralize(_fallback.GetUnknownIntentFallback(scene));

        try
        {
            var action = scene.AvailableActions.FirstOrDefault(a => a.ActionId == obs.Intent.ActionId);

            if (action is null)
                return Neutralize(_fallback.GetUnknownIntentFallback(scene));

            // Condition gate: if required flags are not set, return the authored blocked narrative.
            var worldFlags = obs.CurrentState.WorldFlags.ToDictionary(f => f.Key, f => f.Value);
            if (!action.IsAvailableFor(worldFlags))
            {
                var blockedText = string.IsNullOrWhiteSpace(action.BlockedNarrative)
                    ? _fallback.GetUnknownIntentFallback(scene).NarrativeText
                    : action.BlockedNarrative;
                var blockedCmds = GameStateEngine.ParseConsequenceString(action.BlockedConsequence);
                return new AgentAction(blockedText, EmotionTag.Neutral, 0f, blockedCmds);
            }

            var commands = GameStateEngine.ParseConsequenceString(action.Consequence);

            // Linia bazowa: agent deterministyczny NIE cechuje wypowiedzi emocjonalnie –
            // narracja jest odczytywana neutralnie. Modulacja emocji TTS to domena
            // AffectiveAgent (wykrycie emocji) i CognitiveAgent (emocja sceny/akcji).
            return new AgentAction(
                action.NarrativeHint,
                EmotionTag.Neutral,
                0f,
                commands);
        }
        catch
        {
            return Neutralize(_fallback.GetErrorFallback());
        }
    }

    /// <summary>Wymusza neutralną barwę głosu – agent deterministyczny nie cechuje emocjonalnie.</summary>
    private static AgentAction Neutralize(AgentAction action) =>
        action with { Emotion = EmotionTag.Neutral, EmotionIntensity = 0f };
}
