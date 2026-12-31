using System.Diagnostics;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class ClaudeSessionChildrenTests : IAsyncDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private readonly FakeClaudeRun _run = new();
    private readonly FakeClaudeRun _other = new();

    public async ValueTask DisposeAsync()
    {
        await _run.DisposeAsync();
        await _other.DisposeAsync();
    }

    [Fact]
    public async Task Clean_stop_leaves_no_child_when_claude_exits_on_closed_input()
    {
        var session = await _run.StartAsync("""{"spawnChild":true}""", """{"waitInput":true}""");
        using var child = await _run.WaitForChildAsync();

        await session.StopAsync(TimeSpan.FromSeconds(5));

        await AssertEndsAsync(child);
    }

    [Fact]
    public async Task Crash_leaves_no_child()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only the job object catches children of a crashed process");
        var session = await _run.StartAsync("""{"spawnChild":true}""", """{"sleepMs":500}""", """{"exit":7}""");
        using var child = await _run.WaitForChildAsync();

        await session.Exited.WaitAsync(Limit, TestContext.Current.CancellationToken);

        await AssertEndsAsync(child);
    }

    [Fact]
    public async Task Ending_one_session_leaves_another_session_and_its_child_running()
    {
        var first = await _run.StartAsync("""{"spawnChild":true}""", """{"waitInput":true}""");
        var second = await _other.StartAsync("""{"spawnChild":true}""", """{"waitInput":true}""");
        using var firstChild = await _run.WaitForChildAsync();
        using var secondChild = await _other.WaitForChildAsync();

        await first.StopAsync(TimeSpan.FromSeconds(5));

        await AssertEndsAsync(firstChild);
        Assert.False(secondChild.HasExited);
        Assert.False(second.Exited.IsCompleted);
    }

    private static async Task AssertEndsAsync(Process child)
    {
        await child.WaitForExitAsync(TestContext.Current.CancellationToken).WaitAsync(Limit, TestContext.Current.CancellationToken);
        Assert.True(child.HasExited);
    }
}
