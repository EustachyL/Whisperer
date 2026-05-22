using Whisperer.Models.Agent;
using Whisperer.Models.Scenario;

namespace Whisperer.Abstractions;

public interface IKeywordMatcher
{
    IntentResult Match(string transcription);
    void LoadScene(SceneDefinition scene);
}
