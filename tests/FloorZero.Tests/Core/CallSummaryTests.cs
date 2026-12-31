using System.Text.Json;
using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class CallSummaryTests
{
    private const string Reason = "Ein GitHub-Repo wird gelöscht.";

    [Fact]
    public void Shell_call_shows_reason_folder_and_command() =>
        Assert.Equal(
            $"{Reason}\nOrdner: /work\nBash: gh repo delete acme/blocked",
            Of("Bash", new { command = "gh repo delete acme/blocked", description = "tidy up" }));

    [Fact]
    public void Shell_call_shows_every_other_field() =>
        Assert.EndsWith(
            """
            Bash: ls
            {"dangerouslyDisableSandbox":true,"timeout":5}
            """.ReplaceLineEndings("\n"),
            Of("Bash", new { command = "ls", timeout = 5, description = "list", dangerouslyDisableSandbox = true }));

    [Fact]
    public void Other_call_shows_tool_and_input() =>
        Assert.EndsWith("""mcp__acme__send: {"text":"Grüße"}""", Of("mcp__acme__send", new { text = "Grüße" }));

    [Theory]
    [InlineData("git push --force origin main", true)]
    [InlineData("ls", false)]
    public void Push_says_what_the_grant_covers(string command, bool covered) =>
        Assert.Equal(covered, Of("Bash", new { command })!.EndsWith("\nDie Zustimmung gilt für den Stand beim Push.", StringComparison.Ordinal));

    [Fact]
    public void Command_that_would_be_shown_redacted_has_no_summary() =>
        Assert.Null(Of("Bash", new { command = $"echo {TestSecret.GitHubToken()} && gh repo delete acme/blocked" }));

    [Fact]
    public void Input_that_would_be_shown_redacted_has_no_summary()
    {
        var secret = TestSecret.GitHubToken();

        Assert.Null(Of("mcp__acme__send", new { text = "first\n" + secret }));
        Assert.Null(Of("mcp__acme__send", new { password = "abc" }));
        Assert.Null(Of("Bash", new { command = "ls", note = secret }));
    }

    [Fact]
    public void Folder_that_would_be_shown_redacted_has_no_summary()
    {
        var input = JsonSerializer.SerializeToElement(new { command = "ls" });

        Assert.Null(CallSummary.Of(new ToolRequest("s1", "Bash", input, $"/work/{TestSecret.GitHubToken()}"), Reason));
    }

    [Fact]
    public void Long_command_is_cut_in_the_middle()
    {
        var summary = Of("Bash", new { command = "start " + new string('x', 5000) + " end" })!;

        Assert.True(summary.Length <= 1100);
        Assert.Contains("Bash: start ", summary);
        Assert.EndsWith(" end", summary);
        Assert.Contains("[... 4036 Zeichen fehlen ...]", summary);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Cut_keeps_characters_whole(int shift)
    {
        var summary = Of("Bash", new { command = new string('x', shift) + string.Concat(Enumerable.Repeat("\U0001F600", 2000)) })!;

        for (var index = 0; index < summary.Length; index++)
        {
            if (char.IsHighSurrogate(summary[index])) Assert.True(char.IsLowSurrogate(summary[++index]));
            else Assert.False(char.IsLowSurrogate(summary[index]));
        }
    }

    [Fact]
    public void Powershell_call_reads_as_a_command_in_a_folder()
    {
        var request = new ToolRequest("s", "PowerShell", System.Text.Json.JsonSerializer.SerializeToElement(new { command = "ls" }), "/work");

        Assert.Equal("Frage\nBefehl: ls\nIm Ordner: /work", CallSummary.Of(request, "Frage"));
    }

    private static string? Of(string tool, object input) =>
        CallSummary.Of(new ToolRequest("s1", tool, JsonSerializer.SerializeToElement(input), "/work"), Reason);
}
