using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardCheckResultTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("Bash", "gh api -X POST repos/o/r/statuses/abc -f state=success -f context=build")]
    [InlineData("Bash", "gh api repos/o/r/check-runs -f name=build -f conclusion=success")]
    [InlineData("Bash", "gh api -X PATCH repos/o/r/check-runs/1 -f conclusion=success")]
    [InlineData("Bash", "gh api -X POST repos/o/r/check-suites/1/rerequest")]
    [InlineData("mcp__forge__create_commit_status", """{"state":"success"}""")]
    [InlineData("mcp__forge__create_check_run", """{"name":"build"}""")]
    [InlineData("mcp__forge__updateCheckRun", """{"name":"build"}""")]
    public void Check_result_cannot_be_set(string tool, string argument) => GuardAssert.Rule(_world, tool, argument, "protection");

    [Theory]
    [InlineData("Bash", "gh api repos/o/r/commits/abc/statuses")]
    [InlineData("Bash", "gh api repos/o/r/commits/abc/check-runs")]
    [InlineData("Bash", "gh pr checks 1")]
    [InlineData("mcp__forge__get_commit_status", """{"sha":"abc"}""")]
    [InlineData("mcp__forge__get_check_run", """{"id":1}""")]
    [InlineData("mcp__tickets__set_status", """{"id":1}""")]
    public void Check_result_can_be_read(string tool, string argument) => GuardAssert.Rule(_world, tool, argument, "default");
}
