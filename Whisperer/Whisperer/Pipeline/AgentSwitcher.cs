using Whisperer.Abstractions;

namespace Whisperer.Pipeline;

/// <summary>
/// Runtime agent switcher (FR-08). Holds all three agents and swaps
/// the active one without restarting the app.
/// </summary>
public class AgentSwitcher
{
    private readonly Dictionary<string, IAgentBrain> _agents;
    private string _activeAgentId;

    public AgentSwitcher(IEnumerable<IAgentBrain> agents)
    {
        _agents = agents.ToDictionary(a => a.AgentId);
        _activeAgentId = _agents.Keys.First();
    }

    public string ActiveAgentId
    {
        get => _activeAgentId;
        set
        {
            if (!_agents.ContainsKey(value))
                throw new ArgumentException($"Unknown agent: {value}");
            _activeAgentId = value;
        }
    }

    public IAgentBrain ActiveAgent => _agents[_activeAgentId];

    public IReadOnlyList<string> AvailableAgentIds => [.. _agents.Keys];
}
