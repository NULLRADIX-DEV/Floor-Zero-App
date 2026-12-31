using FloorZero.Core.Activity;
using FloorZero.Core.Guarding;

namespace FloorZero.Tests.Core;

public sealed class LogGroupsTests
{
    [Theory]
    [InlineData("text", "Hallo", LogGroup.Messages)]
    [InlineData("tool", "mcp__floorzero__delegate", LogGroup.Messages)]
    [InlineData("tool", "mcp__floorzero__message", LogGroup.Messages)]
    [InlineData("tool", "mcp__floorzero__report", LogGroup.Messages)]
    [InlineData("tool", "mcp__floorzero__show", LogGroup.Messages)]
    [InlineData("tool", "Read", LogGroup.Archive)]
    [InlineData("tool", "mcp__floorzero__memory", LogGroup.Archive)]
    [InlineData("tool", "Write", LogGroup.Work)]
    [InlineData("tool", "Bash", LogGroup.Work)]
    [InlineData("tool", "TodoWrite", LogGroup.Work)]
    [InlineData("tool", "mcp__acme__search", LogGroup.Work)]
    [InlineData("tool", "Teleport", LogGroup.Work)]
    [InlineData("tool", "mcp__floorzero__ask_ceo", LogGroup.Decisions)]
    [InlineData("tool", "mcp__floorzero__plan", LogGroup.Decisions)]
    [InlineData("question.blocking", "x", LogGroup.Decisions)]
    [InlineData("Question.blocking", "x", LogGroup.Decisions)]
    [InlineData("tool_denied", "Bash", LogGroup.Trouble)]
    [InlineData("turn_error", "Runde mit Fehler", LogGroup.Trouble)]
    [InlineData("limit_reached", "x", LogGroup.Trouble)]
    [InlineData("limit_extra", "x", LogGroup.Trouble)]
    [InlineData("tool", "read", LogGroup.Work)]
    [InlineData("tool", "Read ", LogGroup.Work)]
    [InlineData("approval.open", "x", LogGroup.Decisions)]
    [InlineData("tool_error", "t1", LogGroup.Trouble)]
    [InlineData("broken", "x", LogGroup.Trouble)]
    [InlineData("account", "x", LogGroup.Trouble)]
    [InlineData("error", "x", LogGroup.Trouble)]
    [InlineData("tool_done", "t1", LogGroup.Details)]
    [InlineData("session", "x", LogGroup.Details)]
    [InlineData("limit", "x", LogGroup.Details)]
    [InlineData("turn", "x", LogGroup.Details)]
    [InlineData("something.new", "x", LogGroup.Details)]
    public void Event_belongs_to_a_group(string kind, string summary, LogGroup group) =>
        Assert.Equal(group, LogGroups.Of(kind, summary));

    [Fact]
    public void Group_of_a_tool_fits_what_it_does()
    {
        Assert.All(ToolNames.ReleasedTools, tool =>
        {
            var expected = ActivityText.Of("tool", tool, null).Kind == ActivityKind.Searching ? LogGroup.Archive : LogGroup.Work;

            Assert.Equal(expected, LogGroups.Of("tool", tool));
        });
    }
}
