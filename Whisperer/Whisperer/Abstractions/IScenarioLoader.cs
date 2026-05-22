using Whisperer.Models.Scenario;

namespace Whisperer.Abstractions;

public interface IScenarioLoader
{
    Task<SceneDefinition> LoadSceneAsync(string sceneId);
    Task<RuleBook> LoadRuleBookAsync();
    Task<IReadOnlyDictionary<string, ItemDefinition>> LoadItemsAsync();
    Task<IReadOnlyDictionary<string, NpcDefinition>> LoadNpcsAsync();
}
