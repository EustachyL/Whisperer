using Whisperer.Models.Agent;
using Whisperer.Models.Scenario;

namespace Whisperer.Agents;

public class FallbackHandler
{
    private static readonly string[] _unknownPhrases =
    [
        "Świat zdaje się wstrzymywać oddech, czekając na twój ruch.",
        "Możliwości roztaczają się przed tobą niczym mgła – żadnej nie możesz dosięgnąć.",
        "Coś w tym miejscu opiera się twojej woli. Spróbuj inaczej.",
        "Słowa rwą się do ust, lecz rzeczywistość ich nie słucha.",
    ];

    private static readonly string[] _errorPhrases =
    [
        "Narracja się urywa – świat oddycha głęboko i czeka.",
        "Chwila zakłócenia. Opowieść toczy się dalej.",
    ];

    private int _unknownIndex;
    private int _errorIndex;

    public AgentAction GetUnknownIntentFallback(SceneDefinition? scene = null)
    {
        var text = _unknownPhrases[_unknownIndex % _unknownPhrases.Length];
        _unknownIndex++;
        var emotion = scene?.AmbientEmotion ?? EmotionTag.Suspense;
        var intensity = scene?.AmbientIntensity ?? 0.4f;
        return AgentAction.Fallback(text, emotion) with { EmotionIntensity = intensity };
    }

    public AgentAction GetErrorFallback()
    {
        var text = _errorPhrases[_errorIndex % _errorPhrases.Length];
        _errorIndex++;
        return AgentAction.Fallback(text, EmotionTag.Neutral);
    }
}
