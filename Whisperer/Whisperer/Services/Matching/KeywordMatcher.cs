using Whisperer.Abstractions;
using Whisperer.Models.Agent;
using Whisperer.Models.Scenario;

namespace Whisperer.Services.Matching;

public class KeywordMatcher : IKeywordMatcher
{
    private readonly Dictionary<string, string> _keywordToActionId = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();

    public void LoadScene(SceneDefinition scene)
    {
        lock (_lock)
        {
            _keywordToActionId.Clear();
            foreach (var action in scene.AvailableActions)
            {
                foreach (var kw in action.TriggerKeywords)
                {
                    _keywordToActionId[kw.ToLowerInvariant()] = action.ActionId;
                }
            }
        }
    }

    public IntentResult Match(string transcription)
    {
        if (string.IsNullOrWhiteSpace(transcription))
            return IntentResult.Unknown;

        var tokens = Tokenize(transcription);

        lock (_lock)
        {
            // Try 3-grams, then 2-grams, then 1-grams
            for (int size = Math.Min(3, tokens.Length); size >= 1; size--)
            {
                for (int i = 0; i <= tokens.Length - size; i++)
                {
                    var ngram = string.Join(" ", tokens[i..(i + size)]);
                    if (_keywordToActionId.TryGetValue(ngram, out var actionId))
                        return new IntentResult(actionId, 1.0, false);
                }
            }
        }

        return IntentResult.Unknown;
    }

    private static string[] Tokenize(string text)
    {
        return text
            .ToLowerInvariant()
            .Split([' ', ',', '.', '!', '?', ';', ':', '-', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);
    }
}
