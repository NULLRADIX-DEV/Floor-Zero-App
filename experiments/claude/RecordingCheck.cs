using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace FloorZero.ClaudeExperiments;

internal sealed partial class RecordingCheck(IEnumerable<string> privateWords)
{
    private const double SmallestEpoch = 1_000_000_000;

    private readonly List<string> _findings = [];
    private readonly IReadOnlyList<string> _forbidden =
    [
        "@", "mcp__", "Users", "AppData", Environment.UserName, .. privateWords,
    ];

    private string _place = "";

    public IReadOnlyList<string> Findings(IReadOnlyList<string> lines)
    {
        var streamed = "";
        for (var index = 0; index < lines.Count; index++)
        {
            _place = $"line {index + 1}";
            var frame = JsonNode.Parse(lines[index])!;
            if (!RecordingFields.IsKnownFrame(frame)) Report("unknown kind of frame");
            Visit("", frame);
            streamed += (string?)frame["event"]?["delta"]?["text"];
        }

        // A word can be split over several deltas
        _place = "streamed text";
        CheckText(streamed);
        return _findings;
    }

    private void Visit(string key, JsonNode? node)
    {
        if (RecordingFields.Emptied.Contains(key) && node is not JsonArray { Count: 0 })
        {
            Report($"{key} is not an empty list");
            return;
        }

        switch (node)
        {
            case JsonArray array:
                foreach (var item in array) Visit(key, item);
                break;
            case JsonObject map:
                foreach (var (name, value) in map)
                {
                    if (!RecordingFields.IsKnownKey(name)) Report($"unknown field {name}");
                    Visit(name, value);
                }

                break;
            case JsonValue value:
                CheckValue(key, value);
                break;
        }
    }

    private void CheckValue(string key, JsonValue value)
    {
        if (RecordingFields.FixedValue(key) is { } expected)
        {
            if (value.ToJsonString() != expected.ToJsonString()) Report($"{key} is a real value");
        }
        else if (value.TryGetValue<string>(out var text))
        {
            if (RecordingFields.HoldsId(key) && !RecordingIds.IsFixed(text)) Report($"{key} is an unknown id");
            CheckText(text);
        }
        else if (value.TryGetValue<double>(out var number) && number >= SmallestEpoch)
        {
            Report($"{key} looks like a time");
        }
    }

    private void CheckText(string text)
    {
        for (var number = 0; number < _forbidden.Count; number++)
        {
            if (text.Contains(_forbidden[number], StringComparison.OrdinalIgnoreCase)) Report($"forbidden word {number}");
        }

        if (RecordingIds.HasUnknown(text)) Report("unknown id in text");
        if (RecordingPaths.HasUnknown(text)) Report("path outside the example folders");
        if (!RecordingIds.IsFixed(text) && TimeLike().IsMatch(text)) Report("time in text");
    }

    private void Report(string finding) => _findings.Add($"{_place}: {finding}");

    [GeneratedRegex(@"[0-9]{4}-[0-9]{2}-[0-9]{2}(?![0-9-])|(?<![0-9])[0-9]{10,}")]
    private static partial Regex TimeLike();
}
