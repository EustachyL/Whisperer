using Whisperer.Models.Agent;

namespace Whisperer.Abstractions;

public interface IAgentBrain
{
    string AgentId { get; }
    Task<AgentAction> ProcessObservation(AgentObservation obs, CancellationToken ct = default);
}
