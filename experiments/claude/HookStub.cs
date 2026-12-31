using System.Text.Json.Nodes;

namespace FloorZero.ClaudeExperiments;

internal static class HookStub
{
    public static async Task<int> RunAsync(string decision, string logFolder)
    {
        var received = await Console.In.ReadToEndAsync();
        await File.WriteAllTextAsync(Path.Combine(logFolder, $"hook-{DateTime.UtcNow:HHmmss.fff}-{Environment.ProcessId}.json"), received);
        var output = new JsonObject
        {
            ["hookEventName"] = "PreToolUse",
            ["permissionDecision"] = decision,
            ["permissionDecisionReason"] = $"stub says {decision}",
        };
        Console.Write(new JsonObject { ["hookSpecificOutput"] = output }.ToJsonString());
        return 0;
    }
}
