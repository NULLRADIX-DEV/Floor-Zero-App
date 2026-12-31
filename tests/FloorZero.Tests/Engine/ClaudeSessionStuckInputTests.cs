using System.Diagnostics;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class ClaudeSessionStuckInputTests : IAsyncDisposable
{
    private static readonly string Big = new('x', 1024 * 1024);
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private readonly FakeClaudeRun _run = new();

    public ValueTask DisposeAsync() => _run.DisposeAsync();

    [Fact]
    public async Task Send_stops_waiting_when_cancelled_while_the_child_does_not_read()
    {
        var session = await _run.StartAsync("""{"sleepMs":60000}""");
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => session.SendAsync(Big, cancellation.Token).WaitAsync(Limit, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Interrupt_returns_false_at_its_deadline_while_a_write_is_stuck()
    {
        var session = await _run.StartAsync("""{"sleepMs":60000}""");
        _ = session.SendAsync(Big, CancellationToken.None);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        var watch = Stopwatch.StartNew();

        var answered = await session.InterruptAsync(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken).WaitAsync(Limit, TestContext.Current.CancellationToken);

        Assert.False(answered);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(4));
    }

    [Fact]
    public async Task Stop_after_dispose_with_a_stuck_write_does_not_throw()
    {
        var session = await _run.StartAsync("""{"sleepMs":60000}""");
        _ = session.SendAsync(Big, CancellationToken.None);
        await Task.Delay(300, TestContext.Current.CancellationToken);

        await session.DisposeAsync();
        await session.StopAsync(TimeSpan.FromSeconds(1));
        await session.DisposeAsync();
    }
}
