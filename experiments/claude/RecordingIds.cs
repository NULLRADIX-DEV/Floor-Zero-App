using System.Text.RegularExpressions;

namespace FloorZero.ClaudeExperiments;

internal sealed partial class RecordingIds
{
    private readonly Dictionary<string, string> _fixedIds = [];
    private readonly Dictionary<string, int> _counters = [];

    public static bool IsFixed(string id) => FixedPattern().IsMatch(id);

    public static bool HasUnknown(string text) => KnownPattern().Matches(text).Any(match => !IsFixed(match.Value));

    // Task and run ids have no pattern, so they are learned from their keys
    public void Learn(string id, string kind) => Fix(id, kind);

    public string Replace(string text)
    {
        var replaced = KnownPattern().Replace(text, match => Fix(match.Value, match.Groups["kind"].Success ? match.Groups["kind"].Value : "uuid"));
        return _fixedIds.OrderByDescending(pair => pair.Key.Length).Aggregate(replaced, (current, pair) => current.Replace(pair.Key, pair.Value));
    }

    private string Fix(string id, string kind)
    {
        if (id.Length == 0 || IsFixed(id)) return id;
        if (_fixedIds.TryGetValue(id, out var known)) return known;
        var number = _counters[kind] = _counters.GetValueOrDefault(kind) + 1;
        return _fixedIds[id] = kind == "uuid" ? $"00000000-0000-4000-8000-{number:D12}" : $"{kind}_{number:D3}";
    }

    [GeneratedRegex("[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}|(?<kind>msg|toolu|req)_[A-Za-z0-9]{16,}", RegexOptions.IgnoreCase)]
    private static partial Regex KnownPattern();

    [GeneratedRegex("^(00000000-0000-4000-8000-[0-9]{12}|(msg|toolu|req|task|run)_[0-9]{3}|1)$")]
    private static partial Regex FixedPattern();
}
