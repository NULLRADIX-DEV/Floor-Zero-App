using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class EventOutboxFaultTests : IDisposable
{
    private readonly OutboxHarness _harness = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _harness.Dispose();

    [Fact]
    public async Task Poison_event_does_not_block_others()
    {
        var poison = EventSamples.Create(summary: "poison");
        _harness.Writer.Refuses = e => e.Uid == poison.Uid;
        await using var outbox = _harness.NewOutbox();
        var good = Enumerable.Range(0, 7).Select(i => EventSamples.Create(summary: $"good {i}")).ToList();
        good.Insert(3, poison);
        good.ForEach(outbox.Post);

        await outbox.FlushAsync(Ct);

        Assert.Equal(7, _harness.Writer.Stored.Count);
        Assert.DoesNotContain(_harness.Writer.Stored, e => e.Uid == poison.Uid);
        Assert.Empty(JournalFiles.Paths(_harness.Folder));
        Assert.Single(Directory.GetFiles(Path.Combine(_harness.Folder, "rejected"), $"{poison.Uid:N}.json"));
        Assert.Contains(poison.Uid.ToString("N"), Assert.Single(_harness.Problems));
        Assert.True(outbox.Online);
    }

    [Fact]
    public async Task Poison_event_gets_three_tries()
    {
        var attempts = 0;
        _harness.Writer.Refuses = _ => ++attempts < 3;
        await using var outbox = _harness.NewOutbox();
        outbox.Post(EventSamples.Create());

        await outbox.FlushAsync(Ct);

        Assert.Single(_harness.Writer.Stored);
        Assert.Empty(_harness.Problems);
    }

    [Fact]
    public async Task Full_disk_keeps_events_in_memory()
    {
        await using var outbox = _harness.NewOutbox(_harness.BrokenFolder());

        outbox.Post(EventSamples.Create());
        outbox.Post(EventSamples.Create());

        Assert.False(outbox.Online);
        Assert.Single(_harness.Problems);
        await outbox.FlushAsync(Ct);
        Assert.Equal(2, _harness.Writer.Stored.Count);
        Assert.Single(_harness.Problems);
    }

    [Fact]
    public async Task Memory_survives_a_failed_send()
    {
        await using var outbox = _harness.NewOutbox(_harness.BrokenFolder());
        outbox.Post(EventSamples.Create());
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");
        await outbox.FlushAsync(Ct);

        _harness.Writer.FailBeforeStoring = null;
        await outbox.FlushAsync(Ct);

        Assert.Single(_harness.Writer.Stored);
    }

    [Fact]
    public async Task Memory_keeps_only_the_newest_10000_events()
    {
        await using var outbox = _harness.NewOutbox(_harness.BrokenFolder());
        var events = Enumerable.Range(0, 10_005).Select(_ => EventSamples.Create()).ToList();

        events.ForEach(outbox.Post);
        await outbox.FlushAsync(Ct);

        Assert.Equal(events.Skip(5).Select(e => e.Uid).Order(), _harness.Writer.Stored.Select(e => e.Uid).Order());
    }

    [Fact]
    public async Task Two_processes_do_not_share_a_file()
    {
        var other = new FakeEventWriter();
        await using var first = _harness.NewOutbox();
        await using var second = _harness.NewOutbox(writer: other);
        first.Post(EventSamples.Create(summary: "first"));
        second.Post(EventSamples.Create(summary: "second"));

        Assert.Equal(2, JournalFiles.Paths(_harness.Folder).Count);
        await first.FlushAsync(Ct);

        Assert.Equal("first", Assert.Single(_harness.Writer.Stored).Summary);
        Assert.Contains("second", Assert.Single(JournalFiles.Lines(_harness.Folder)));
        await second.FlushAsync(Ct);
        Assert.Equal("second", Assert.Single(other.Stored).Summary);
    }

    [Fact]
    public async Task Failures_back_off_up_to_30_seconds()
    {
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");
        await using var outbox = _harness.NewOutbox();
        outbox.Post(EventSamples.Create());
        await Wait.UntilAsync(() => _harness.Time.PendingTimers == 1);
        _harness.Time.Advance(TimeSpan.FromMilliseconds(250));
        await Wait.UntilAsync(() => _harness.Writer.Calls == 1);

        var calls = 1;
        foreach (var wait in new[] { 500, 1000, 2000, 4000, 8000, 16000, 30000, 30000 })
        {
            await Wait.UntilAsync(() => _harness.Time.PendingTimers == 1);
            _harness.Time.Advance(TimeSpan.FromMilliseconds(wait - 1));
            Assert.Equal(calls, _harness.Writer.Calls);
            _harness.Time.Advance(TimeSpan.FromMilliseconds(1));
            await Wait.UntilAsync(() => _harness.Writer.Calls == calls + 1);
            calls++;
        }
    }

    [Fact]
    public async Task Sending_goes_back_to_250_ms_after_recovery()
    {
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");
        await using var outbox = _harness.NewOutbox();
        outbox.Post(EventSamples.Create());
        await Wait.UntilAsync(() => _harness.Time.PendingTimers == 1);
        _harness.Time.Advance(TimeSpan.FromMilliseconds(250));
        await Wait.UntilAsync(() => _harness.Writer.Calls == 1);
        await Wait.UntilAsync(() => _harness.Time.PendingTimers == 1);
        _harness.Writer.FailBeforeStoring = null;
        _harness.Time.Advance(TimeSpan.FromMilliseconds(500));
        await Wait.UntilAsync(() => _harness.Writer.Stored.Count == 1);
        await Wait.UntilAsync(() => _harness.Time.PendingTimers == 1);

        outbox.Post(EventSamples.Create());
        _harness.Time.Advance(TimeSpan.FromMilliseconds(250));

        await Wait.UntilAsync(() => _harness.Writer.Stored.Count == 2);
    }

    [Fact]
    public async Task Dispose_gives_up_after_5_seconds_and_keeps_the_file()
    {
        _harness.Writer.Gate = new TaskCompletionSource();
        try
        {
            var outbox = _harness.NewOutbox();
            outbox.Post(EventSamples.Create());

            var disposing = outbox.DisposeAsync().AsTask();
            await Wait.UntilAsync(() => _harness.Writer.Calls == 1);
            Assert.False(disposing.IsCompleted);
            _harness.Time.Advance(TimeSpan.FromSeconds(5));
            await disposing;

            Assert.Single(JournalFiles.Lines(_harness.Folder));
        }
        finally
        {
            _harness.Writer.Gate.TrySetResult();
        }
    }

    [Fact]
    public async Task Second_dispose_does_nothing()
    {
        var outbox = _harness.NewOutbox();
        await outbox.DisposeAsync();

        Assert.Null(await Record.ExceptionAsync(async () => await outbox.DisposeAsync()));
    }
}
