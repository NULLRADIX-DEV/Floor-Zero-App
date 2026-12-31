using System.Text.Json;
using FloorZero.Engine.Claude;

namespace FloorZero.Tests.Engine;

public sealed class ClaudeInputTests
{
    [Fact]
    public void User_message_with_newlines_and_umlauts_stays_one_line()
    {
        const string text = "Zeile eins\nZeile \"zwei\"\r\nÜbergrößen äöü";

        var line = ClaudeInput.UserMessage("msg-1", text);

        Assert.DoesNotContain('\n', line);
        Assert.DoesNotContain('\r', line);
        using var document = JsonDocument.Parse(line);
        var root = document.RootElement;
        Assert.Equal("user", root.GetProperty("type").GetString());
        Assert.Equal("msg-1", root.GetProperty("uuid").GetString());
        Assert.Equal("next", root.GetProperty("priority").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("parent_tool_use_id").ValueKind);
        Assert.Equal("user", root.GetProperty("message").GetProperty("role").GetString());
        Assert.Equal(text, root.GetProperty("message").GetProperty("content").GetString());
    }

    [Fact]
    public void Interrupt_matches_documented_format()
    {
        Assert.Equal("""{"type":"control_request","request_id":"req-7","request":{"subtype":"interrupt"}}""", ClaudeInput.Interrupt("req-7"));
    }
}
