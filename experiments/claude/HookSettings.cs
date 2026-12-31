using System.Text.Json.Nodes;

namespace FloorZero.ClaudeExperiments;

internal static class HookSettings
{
    public static string Build(Workspace workspace, string decision)
    {
        var hook = new JsonObject
        {
            ["type"] = "command",
            ["command"] = Environment.ProcessPath,
            ["args"] = new JsonArray("hook", decision, workspace.Logs),
            ["timeout"] = 30,
            ["onFailure"] = "block",
        };
        var matcher = new JsonObject { ["matcher"] = "*", ["hooks"] = new JsonArray(hook) };
        return new JsonObject { ["hooks"] = new JsonObject { ["PreToolUse"] = new JsonArray(matcher) } }.ToJsonString();
    }
}
