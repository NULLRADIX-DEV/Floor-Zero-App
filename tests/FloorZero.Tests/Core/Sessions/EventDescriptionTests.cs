using System.Text.Json;
using FloorZero.Core.Events;

namespace FloorZero.Tests.Core.Sessions;

public sealed class EventDescriptionTests
{
    [Fact]
    public void Tool_input_is_kept_as_written()
    {
        const string input = """{"command": "ls  -la"}""";
        using var document = JsonDocument.Parse(input);

        var described = EventDescription.Of(new ToolCalled("t1", "Bash", document.RootElement, false));

        Assert.Equal(new EventDescription("tool", "Bash", input), described);
    }

    [Fact]
    public void Texts_results_and_turns_are_kept()
    {
        Assert.Equal(new EventDescription("text", "Hallo"), EventDescription.Of(new AssistantText("Hallo")));
        Assert.Equal(new EventDescription("tool_error", "t1", "nein"), EventDescription.Of(new ToolFinished("t1", true, "nein")));
        Assert.Equal(new EventDescription("tool_done", "t1", "ja"), EventDescription.Of(new ToolFinished("t1", false, "ja", ToolApproval.ByHook)));
        Assert.Equal("turn", EventDescription.Of(new TurnEnded("s", false, "fertig", 0.5m, null, null))!.Kind);
        Assert.Equal("session", EventDescription.Of(new SessionStarted("s", "haiku", "1.0.0"))!.Kind);
        Assert.Equal("account", EventDescription.Of(new AccountUnusable("authentication_failed"))!.Kind);
        Assert.Equal("broken", EventDescription.Of(new BrokenLine("kaputt"))!.Kind);
    }

    [Fact]
    public void Refused_call_is_kept_with_tool_and_reason()
    {
        const string reason = "PreToolUse:Bash hook error: nein";

        Assert.Equal(new EventDescription("tool_denied", "Bash", reason),
            EventDescription.Of(new ToolFinished("t1", true, reason, Refused: true, Tool: "Bash")));
        Assert.Equal(new EventDescription("tool_denied", "", reason),
            EventDescription.Of(new ToolFinished("t1", true, reason, Refused: true)));
    }

    [Fact]
    public void Failed_round_has_its_own_kind()
    {
        Assert.Equal(new EventDescription("turn_error", "Runde mit Fehler", "kaputt"),
            EventDescription.Of(new TurnEnded("s", true, "kaputt", 0m, null, null)));
        Assert.Equal("turn", EventDescription.Of(new TurnEnded("s", false, "fertig", 0m, null, null))!.Kind);
    }

    [Theory]
    [InlineData("rejected", false, "limit_reached")]
    [InlineData("rejected", true, "limit_extra")]
    [InlineData("allowed", true, "limit_extra")]
    [InlineData("allowed_warning", false, "limit")]
    [InlineData("allowed", false, "limit")]
    public void Limit_says_whether_work_stops_or_costs(string status, bool overage, string kind) =>
        Assert.Equal(new EventDescription(kind, $"five_hour: {status}"),
            EventDescription.Of(new LimitReported(status, null, null, "five_hour", overage)));

    [Fact]
    public void Deltas_and_receipts_are_not_kept()
    {
        foreach (var claudeEvent in new ClaudeEvent[]
                 {
                     new TextDelta("a"), new MessageQueued("m"), new MessageAccepted("m"), new ControlAnswered("r", true),
                     new BackgroundTasksChanged(1), new UnknownEvent("x"),
                 })
        {
            Assert.Null(EventDescription.Of(claudeEvent));
        }
    }
}
