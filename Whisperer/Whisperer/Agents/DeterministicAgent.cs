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
        if (obs.Intent.IsUnknown)
        {
            var scene = await _loader.LoadSceneAsync(obs.CurrentState.CurrentSceneId);
            return _fallback.GetUnknownIntentFallback(scene);
        }

        try
        {
            var scene = await _loader.LoadSceneAsync(obs.CurrentState.CurrentSceneId);
            var action = scene.AvailableActions.FirstOrDefault(a => a.ActionId == obs.Intent.ActionId);

            if (action is null)
                return _fallback.GetUnknownIntentFallback(scene);

            var commands = GameStateEngine.ParseConsequenceString(action.Consequence);

            return new AgentAction(
                action.NarrativeHint,
                action.AmbientEmotion,
                action.AmbientIntensity,
                commands);
        }
        catch
        {
            return _fallback.GetErrorFallback();
        }
    }
}
