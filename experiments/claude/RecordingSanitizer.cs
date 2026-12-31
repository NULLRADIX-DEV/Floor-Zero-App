using System.Text.Json.Nodes;

namespace FloorZero.ClaudeExperiments;

internal sealed class RecordingSanitizer
{
    private readonly RecordingIds _ids = new();
    private readonly RecordingPaths _paths = new();

    public static IReadOnlyList<string> Rewrite(IEnumerable<string> lines)
    {
        var sanitizer = new RecordingSanitizer();
        var frames = lines.Select(line => JsonNode.Parse(line)!).ToList();
        frames.ForEach(sanitizer.LearnIds);
        return [.. frames.Select(frame => sanitizer.Clean("", frame)!.ToJsonString())];
    }

    private void LearnIds(JsonNode? node)
    {
        if (node is JsonArray array)
        {
            foreach (var item in array) LearnIds(item);
        }

        if (node is not JsonObject map) return;
        foreach (var (key, value) in map)
        {
            if (key is "task_id" or "backgroundTaskId") _ids.Learn((string)value!, "task");
            else if (key is "run_id" or "runId") _ids.Learn((string)value!, "run");
            else LearnIds(value);
        }
    }

    private JsonNode? Clean(string key, JsonNode? node) => node switch
    {
        _ when RecordingFields.Emptied.Contains(key) => new JsonArray(),
        JsonObject map => new JsonObject(map
            .Where(pair => !RecordingFields.Dropped.Contains(pair.Key))
            .Select(pair => KeyValuePair.Create(_ids.Replace(pair.Key), Clean(pair.Key, pair.Value)))),
        JsonArray array => new JsonArray([.. array.Select(item => Clean(key, item))]),
        JsonValue when RecordingFields.FixedValue(key) is { } value => value,
        JsonValue when RecordingFields.Blanked.Contains(key) => "",
        JsonValue value when value.TryGetValue<string>(out var text) => _ids.Replace(_paths.Replace(text)),
        _ => node?.DeepClone(),
    };
}
