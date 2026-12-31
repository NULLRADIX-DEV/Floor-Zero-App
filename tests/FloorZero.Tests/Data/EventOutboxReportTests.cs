using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class EventOutboxReportTests : IDisposable
{
    private readonly OutboxHarness _harness = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _harness.Dispose();

    private static JournalAccess Opening(Func<Exception?> fault) =>
        JournalAccess.Disk with { Create = path => new FaultyFileStream(path, fault) };

    [Fact]
    public async Task Post_survives_a_throwing_problem_handler()
    {
        await using var outbox = _harness.NewOutbox(_harness.BrokenFolder());
        outbox.Problem += _ => throw new InvalidOperationException("handler");

        Assert.Null(Record.Exception(() => outbox.Post(EventSamples.Create())));
    }

    [Fact]
    public async Task Sending_survives_a_throwing_problem_handler()
    {
        await using var outbox = _harness.NewOutbox();
        outbox.Problem += _ => throw new InvalidOperationException("handler");
        outbox.Post(EventSamples.Create());
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");

        Assert.Null(await Record.ExceptionAsync(() => outbox.FlushAsync(Ct)));

        _harness.Writer.FailBeforeStoring = null;
        await outbox.FlushAsync(Ct);
        Assert.Single(_harness.Writer.Stored);
    }

    [Fact]
    public async Task Dispose_releases_the_journal_when_the_handler_throws()
    {
        var outbox = _harness.NewOutbox();
        outbox.Problem += _ => throw new InvalidOperationException("handler");
        outbox.Post(EventSamples.Create());
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");

        await outbox.DisposeAsync();

        var path = Assert.Single(JournalFiles.Paths(_harness.Folder));
        await using var exclusive = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
    }

    [Fact]
    public async Task Database_failure_is_reported_once()
    {
        await using var outbox = _harness.NewOutbox();
        outbox.Post(EventSamples.Create());
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");

        for (var i = 0; i < 3; i++)
        {
            await outbox.FlushAsync(Ct);
        }

        Assert.Equal("Die Datenbank ist nicht erreichbar. Die Ereignisse werden aufbewahrt und später nachgesendet.", Assert.Single(_harness.Problems));
    }

    [Fact]
    public async Task Disk_failure_during_a_database_outage_is_reported()
    {
        var failing = false;
        await using var outbox = _harness.NewOutbox(_harness.NewJournal(Opening(() => failing ? new IOException("disk full") : null)));
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");
        outbox.Post(EventSamples.Create());
        await outbox.FlushAsync(Ct);
        Assert.Single(_harness.Problems);

        failing = true;
        outbox.Post(EventSamples.Create());

        Assert.Equal(2, _harness.Problems.Count);
        Assert.Equal("Die Festplatte nimmt keine Ereignisse an. Sie warten im Arbeitsspeicher, bis die Datenbank sie annimmt.", _harness.Problems[1]);
    }

    [Fact]
    public async Task Dropped_events_are_reported_with_their_number_at_most_once_a_minute()
    {
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");
        await using var outbox = _harness.NewOutbox(_harness.BrokenFolder());
        for (var i = 0; i < 10_001; i++) outbox.Post(EventSamples.Create());
        Assert.Single(_harness.Problems, text => text == "Ereignisse verworfen: 1. Weder Festplatte noch Datenbank nimmt sie an, sie fehlen in der Anzeige.");

        for (var i = 0; i < 3; i++) outbox.Post(EventSamples.Create());
        Assert.Single(_harness.Problems, text => text.Contains("verworfen"));

        _harness.Time.Advance(TimeSpan.FromSeconds(61));
        await outbox.FlushAsync(Ct);
        Assert.Single(_harness.Problems, text => text.Contains("Ereignisse verworfen: 3."));
    }

    private int ReportedDrops() => _harness.Problems
        .Select(text => Regex.Match(text, @"^Ereignisse verworfen: (\d+)\."))
        .Where(match => match.Success)
        .Sum(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));

    [Fact]
    public async Task Drops_after_the_first_report_are_reported_after_a_minute()
    {
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");
        await using var outbox = _harness.NewOutbox(_harness.BrokenFolder());
        for (var i = 0; i < 10_500; i++) outbox.Post(EventSamples.Create());
        _harness.Writer.FailBeforeStoring = null;
        await outbox.FlushAsync(Ct);

        _harness.Time.Advance(TimeSpan.FromMinutes(1));
        await outbox.FlushAsync(Ct);

        Assert.Equal(500, ReportedDrops());
    }

    [Fact]
    public async Task Outstanding_drops_are_reported_while_the_database_is_down()
    {
        Directory.CreateDirectory(_harness.Folder);
        await File.WriteAllTextAsync(Path.Combine(_harness.Folder, "00-dead-000001.jsonl"),
            JsonSerializer.Serialize(EventSamples.Create()) + "\n", Ct);
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");
        await using var outbox = _harness.NewOutbox(_harness.NewJournal(JournalAccess.Disk with
        {
            Create = _ => throw new IOException("disk full"),
        }));
        for (var i = 0; i < 10_003; i++) outbox.Post(EventSamples.Create());

        _harness.Time.Advance(TimeSpan.FromMinutes(1));
        await outbox.FlushAsync(Ct);

        Assert.Equal(3, ReportedDrops());
    }

    [Fact]
    public async Task Clock_that_is_set_back_does_not_hold_back_the_drop_report()
    {
        await using var outbox = _harness.NewOutbox(_harness.BrokenFolder());
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");
        for (var i = 0; i < 10_003; i++) outbox.Post(EventSamples.Create());

        _harness.Time.SetBack(TimeSpan.FromDays(1));
        _harness.Time.Advance(TimeSpan.FromMinutes(1));
        await outbox.FlushAsync(Ct);

        Assert.Equal(3, ReportedDrops());
    }

    [Fact]
    public async Task Drops_while_a_failed_send_is_put_back_are_counted()
    {
        await using var outbox = _harness.NewOutbox(_harness.BrokenFolder());
        for (var i = 0; i < 10_000; i++) outbox.Post(EventSamples.Create());
        _harness.Writer.Gate = new TaskCompletionSource();
        var flush = outbox.FlushAsync(Ct);
        await Wait.UntilAsync(() => _harness.Writer.Calls == 1);
        for (var i = 0; i < 5; i++) outbox.Post(EventSamples.Create());

        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");
        _harness.Writer.Gate.SetResult();
        await flush;

        Assert.Equal(5, ReportedDrops());
    }

    [Fact]
    public async Task Drops_while_refused_events_are_put_back_are_counted()
    {
        await using var outbox = _harness.NewOutbox(_harness.BrokenFolder());
        for (var i = 0; i < 10_000; i++) outbox.Post(EventSamples.Create());
        _harness.Writer.Refuses = _ => true;
        var posted = false;
        _harness.Writer.OnAppend = () =>
        {
            if (posted) return;
            posted = true;
            for (var i = 0; i < 5; i++) outbox.Post(EventSamples.Create());
        };

        await outbox.FlushAsync(Ct);

        Assert.Equal(5, ReportedDrops());
    }

    [Fact]
    public async Task Dispose_reports_the_drops_that_are_still_outstanding()
    {
        var outbox = _harness.NewOutbox(_harness.BrokenFolder());
        for (var i = 0; i < 10_007; i++) outbox.Post(EventSamples.Create());

        await outbox.DisposeAsync();

        Assert.Equal(7, ReportedDrops());
    }

    [Fact]
    public async Task Memory_events_reach_the_journal_at_dispose()
    {
        var failing = true;
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");
        var outbox = _harness.NewOutbox(_harness.NewJournal(Opening(() => failing ? new IOException("disk full") : null)));
        outbox.Post(EventSamples.Create());
        outbox.Post(EventSamples.Create());

        failing = false;
        await outbox.DisposeAsync();

        Assert.Equal(2, JournalFiles.Lines(_harness.Folder).Count);
    }

    [Fact]
    public async Task Events_lost_at_dispose_are_reported_with_their_number()
    {
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");
        var outbox = _harness.NewOutbox(_harness.BrokenFolder());
        outbox.Post(EventSamples.Create());
        outbox.Post(EventSamples.Create());

        await outbox.DisposeAsync();

        Assert.Contains(_harness.Problems, text => text == "Ereignisse verloren: 2. Sie ließen sich weder senden noch speichern und fehlen in der Anzeige.");
    }

    [Fact]
    public async Task Database_error_during_dispose_still_saves_the_memory()
    {
        var failing = true;
        var outbox = _harness.NewOutbox(_harness.NewJournal(Opening(() => failing ? new IOException("disk full") : null)));
        outbox.Post(EventSamples.Create());
        Task? disposing = null;
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");
        _harness.Writer.OnAppend = () =>
        {
            if (disposing is not null) return;
            failing = false;
            disposing = outbox.DisposeAsync().AsTask();
        };

        await Wait.UntilAsync(() => _harness.Time.PendingTimers == 1);
        _harness.Time.Advance(TimeSpan.FromMilliseconds(250));
        await Wait.UntilAsync(() => disposing is not null);
        await disposing!;

        Assert.Equal(2, _harness.Writer.Calls);
        Assert.Single(JournalFiles.Lines(_harness.Folder));
    }

    [Fact]
    public async Task Post_after_dispose_writes_nothing_and_is_reported_once()
    {
        var outbox = _harness.NewOutbox();
        await outbox.DisposeAsync();

        outbox.Post(EventSamples.Create());
        outbox.Post(EventSamples.Create());

        Assert.Empty(JournalFiles.Paths(_harness.Folder));
        Assert.Equal("Floor Zero wird gerade beendet. Ereignisse, die jetzt noch kommen, werden nicht gespeichert.", Assert.Single(_harness.Problems));
    }

    [Fact]
    public async Task Disk_state_recovers_after_a_good_write()
    {
        var failing = true;
        await using var outbox = _harness.NewOutbox(_harness.NewJournal(Opening(() => failing ? new IOException("disk full") : null)));
        outbox.Post(EventSamples.Create());
        Assert.False(outbox.Online);

        failing = false;
        outbox.Post(EventSamples.Create());
        await outbox.FlushAsync(Ct);

        Assert.True(outbox.Online);
    }

    [Fact]
    public async Task Read_only_disk_keeps_events_in_memory()
    {
        await using var outbox = _harness.NewOutbox(_harness.NewJournal(Opening(() => new UnauthorizedAccessException("read only"))));

        Assert.Null(Record.Exception(() => outbox.Post(EventSamples.Create())));

        await outbox.FlushAsync(Ct);
        Assert.Single(_harness.Writer.Stored);
    }
}
