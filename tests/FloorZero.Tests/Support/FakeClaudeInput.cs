using System.Text.Json;

namespace FloorZero.Tests.Support;

public static class FakeClaudeInput
{
    // Null for a line that is no message
    public static string? Text(string line)
    {
        using var message = JsonDocument.Parse(line);
        return message.RootElement.GetProperty("type").GetString() == "user"
            ? message.RootElement.GetProperty("message").GetProperty("content").GetString()
            : null;
    }
}
