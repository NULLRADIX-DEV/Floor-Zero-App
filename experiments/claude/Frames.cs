using System.Text.Json.Nodes;

namespace FloorZero.ClaudeExperiments;

internal static class Frames
{
    public static JsonObject User(string text, string? priority = null, bool human = false)
    {
        var frame = new JsonObject
        {
            ["type"] = "user",
            ["message"] = new JsonObject { ["role"] = "user", ["content"] = text },
            ["parent_tool_use_id"] = null,
            ["uuid"] = Guid.NewGuid().ToString(),
        };
        if (priority is not null) frame["priority"] = priority;
        if (human) frame["origin"] = new JsonObject { ["kind"] = "human" };
        return frame;
    }

    public static JsonObject Interrupt(bool cancelQueued = false)
    {
        var request = new JsonObject { ["subtype"] = "interrupt" };
        if (cancelQueued) request["cancel_queued"] = true;
        return new JsonObject { ["type"] = "control_request", ["request_id"] = "1", ["request"] = request };
    }
}
