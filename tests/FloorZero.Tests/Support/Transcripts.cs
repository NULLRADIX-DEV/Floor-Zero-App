using FloorZero.Engine.Accounts;

namespace FloorZero.Tests.Support;

public static class Transcripts
{
    public static string Write(ClaudeAccount account, string sessionId)
    {
        var folder = Path.Combine(account.ConfigDirectory, "projects", "work");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"{sessionId}.jsonl");
        File.WriteAllText(path, "{}");
        return path;
    }
}
