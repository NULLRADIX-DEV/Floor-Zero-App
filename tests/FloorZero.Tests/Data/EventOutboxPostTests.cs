using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class EventOutboxPostTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private readonly OutboxHarness _harness = new();

    public void Dispose() => _harness.Dispose();

    private static Thread Posting(EventOutbox outbox)
    {
        var thread = new Thread(() => outbox.Post(EventSamples.Create())) { IsBackground = true };
        thread.Start();
        return thread;
    }

    [Fact]
    public async Task Handler_may_wait_for_a_lock_whose_holder_posts()
    {
        var host = new Lock();
        using var reported = new ManualResetEventSlim();
        await using var outbox = _harness.NewOutbox(_harness.BrokenFolder());
        outbox.Problem += _ =>
        {
            reported.Set();
            lock (host)
            {
            }
        };
        Thread first;
        bool returned;

        lock (host)
        {
            first = Posting(outbox);
            Assert.True(reported.Wait(Patience, TestContext.Current.CancellationToken));
            returned = Posting(outbox).Join(Patience);
        }

        first.Join();
        Assert.True(returned);
    }

    [Fact]
    public async Task Slow_handler_does_not_stop_another_poster()
    {
        using var reported = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        await using var outbox = _harness.NewOutbox(_harness.BrokenFolder());
        outbox.Problem += _ =>
        {
            reported.Set();
            release.Wait();
        };
        var first = Posting(outbox);
        Assert.True(reported.Wait(Patience, TestContext.Current.CancellationToken));

        var returned = Posting(outbox).Join(Patience);

        release.Set();
        first.Join();
        Assert.True(returned);
    }
}
