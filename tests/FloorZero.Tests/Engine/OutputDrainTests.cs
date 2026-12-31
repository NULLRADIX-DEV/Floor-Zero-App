using FloorZero.Engine.Claude;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class OutputDrainTests
{
    private static readonly TimeSpan Idle = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan Total = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(1);

    private readonly ManualTimeProvider _time = new();

    [Fact]
    public async Task Silent_output_ends_after_the_idle_limit()
    {
        using var cancellation = new CancellationTokenSource();
        var waiting = new OutputDrain(Idle, Total, cancellation, _time).WaitAsync(Pending(cancellation.Token));

        await AdvanceAsync(Idle - Tick);
        await Wait.UntilAsync(() => _time.PendingTimers > 0);
        Assert.False(cancellation.IsCancellationRequested);

        await AdvanceAsync(Tick);
        await waiting;

        Assert.True(cancellation.IsCancellationRequested);
    }

    [Fact]
    public async Task Output_that_never_stops_ends_after_the_total_limit()
    {
        using var cancellation = new CancellationTokenSource();
        var drain = new OutputDrain(Idle, Total, cancellation, _time);
        var waiting = drain.WaitAsync(Pending(cancellation.Token));

        for (var step = 1; step < 10; step++)
        {
            await AdvanceAsync(Total / 10);
            drain.MarkData();
            Assert.False(cancellation.IsCancellationRequested);
        }

        await AdvanceAsync(Total / 10);
        await waiting;

        Assert.True(cancellation.IsCancellationRequested);
    }

    [Fact]
    public async Task Finished_output_returns_without_cancelling()
    {
        using var cancellation = new CancellationTokenSource();
        var drain = new OutputDrain(Idle, Total, cancellation, _time);

        await drain.WaitAsync(Task.CompletedTask);

        Assert.False(cancellation.IsCancellationRequested);
    }

    // The drain sets its next timer on another thread
    private async Task AdvanceAsync(TimeSpan by)
    {
        await Wait.UntilAsync(() => _time.PendingTimers > 0);
        _time.Advance(by);
    }

    private static async Task Pending(CancellationToken cancellation)
    {
        try
        {
            await Task.Delay(Timeout.Infinite, cancellation);
        }
        catch (OperationCanceledException)
        {
        }
    }
}
