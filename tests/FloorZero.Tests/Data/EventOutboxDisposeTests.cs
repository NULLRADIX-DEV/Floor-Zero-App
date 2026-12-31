using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class EventOutboxDisposeTests : IDisposable
{
    private readonly OutboxHarness _harness = new();

    public void Dispose() => _harness.Dispose();

    [Fact]
    public async Task Flush_of_a_caller_running_during_dispose_loses_nothing_silently()
    {
        _harness.Writer.Gate = new TaskCompletionSource();
        try
        {
            var outbox = _harness.NewOutbox(_harness.BrokenFolder());
            for (var i = 0; i < 5; i++) outbox.Post(EventSamples.Create());
            var flush = outbox.FlushAsync(TestContext.Current.CancellationToken);
            await Wait.UntilAsync(() => _harness.Writer.Calls == 1);

            var disposing = outbox.DisposeAsync().AsTask();
            await Wait.UntilAsync(() => flush.IsCompleted);
            await Wait.UntilAsync(() => _harness.Writer.Calls == 2);
            _harness.Time.Advance(TimeSpan.FromSeconds(5));
            await disposing;

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => flush);
            Assert.Contains(_harness.Problems, text => text.Contains("Ereignisse verloren: 5."));
        }
        finally
        {
            _harness.Writer.Gate.TrySetResult();
        }
    }

    [Fact]
    public async Task Disk_that_fails_slowly_is_tried_once_after_the_deadline()
    {
        var tries = 0;
        var slow = false;
        var outbox = _harness.NewOutbox(_harness.NewJournal(JournalAccess.Disk with
        {
            Create = _ =>
            {
                tries++;
                if (slow) _harness.Time.Advance(TimeSpan.FromSeconds(5));
                throw new IOException("disk full");
            },
        }));
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");
        for (var i = 0; i < 100; i++) outbox.Post(EventSamples.Create());
        tries = 0;
        slow = true;

        await outbox.DisposeAsync();

        Assert.Equal(1, tries);
        Assert.Contains(_harness.Problems, text => text.Contains("Ereignisse verloren: 100."));
    }

    [Fact]
    public async Task Event_held_by_a_blocked_flush_is_reported_lost_after_dispose()
    {
        using var blocked = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var outbox = _harness.NewOutbox(_harness.BrokenFolder());
        outbox.Problem += text =>
        {
            if (!text.Contains("nicht beiseitelegen")) return;
            blocked.Set();
            release.Wait(TestContext.Current.CancellationToken);
        };
        _harness.Writer.Refuses = _ => true;
        outbox.Post(EventSamples.Create());
        var flush = Task.Run(() => outbox.FlushAsync(TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);
        try
        {
            await Wait.UntilAsync(() => blocked.IsSet);
            var disposing = outbox.DisposeAsync().AsTask();
            _harness.Time.Advance(TimeSpan.FromSeconds(5));
            await disposing;
        }
        finally
        {
            release.Set();
        }

        await flush;

        Assert.Contains(_harness.Problems, text => text.Contains("Ereignisse verloren: 1."));
    }

    [Fact]
    public async Task Posts_racing_with_dispose_leave_no_file_open()
    {
        for (var round = 0; round < 10; round++)
        {
            var folder = Path.Combine(_harness.Folder, $"{round}");
            var outbox = _harness.NewOutbox(folder);
            using var stop = new CancellationTokenSource();
            var posters = Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
            {
                while (!stop.IsCancellationRequested) outbox.Post(EventSamples.Create());
            }, TestContext.Current.CancellationToken)).ToList();
            await Wait.UntilAsync(() => JournalFiles.Paths(folder).Count > 0);

            await outbox.DisposeAsync();
            await stop.CancelAsync();
            await Task.WhenAll(posters);

            foreach (var path in JournalFiles.Paths(folder))
            {
                await using var exclusive = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
            }
        }
    }

    [Fact]
    public async Task Events_posted_while_dispose_runs_are_kept()
    {
        _harness.Writer.Gate = new TaskCompletionSource();
        try
        {
            var outbox = _harness.NewOutbox();
            outbox.Post(EventSamples.Create());
            var disposing = outbox.DisposeAsync().AsTask();
            await Wait.UntilAsync(() => _harness.Writer.Calls == 1);

            for (var i = 0; i < 20; i++) outbox.Post(EventSamples.Create());
            _harness.Time.Advance(TimeSpan.FromSeconds(5));
            await disposing;

            Assert.Equal(21, JournalFiles.Lines(_harness.Folder).Count);
            Assert.Empty(_harness.Problems);
        }
        finally
        {
            _harness.Writer.Gate.TrySetResult();
        }
    }
}
