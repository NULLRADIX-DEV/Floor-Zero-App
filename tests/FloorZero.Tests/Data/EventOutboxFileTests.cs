using System.Text.Json;
using FloorZero.Core.Events;
using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class EventOutboxFileTests : IDisposable
{
    private readonly OutboxHarness _harness = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _harness.Dispose();

    private string Seed(string name, params string[] lines)
    {
        Directory.CreateDirectory(_harness.Folder);
        var path = Path.Combine(_harness.Folder, name);
        File.WriteAllText(path, string.Concat(lines.Select(line => line + "\n")));
        return path;
    }

    private static string Line(FloorEvent e) => JsonSerializer.Serialize(e);

    [Fact]
    public async Task Undeletable_file_does_not_block_the_rest()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "A read-only file blocks deletion only on Windows");
        var stuck = Seed("00-dead-000001.jsonl", Line(EventSamples.Create()));
        File.SetAttributes(stuck, FileAttributes.ReadOnly);
        try
        {
            await using var outbox = _harness.NewOutbox();
            outbox.Post(EventSamples.Create(summary: "mine"));

            await outbox.FlushAsync(Ct);
            _harness.Time.Advance(TimeSpan.FromMinutes(1));
            await outbox.FlushAsync(Ct);
            await outbox.FlushAsync(Ct);

            Assert.Contains(_harness.Writer.Stored, e => e.Summary == "mine");
            Assert.Single(_harness.Problems, text => text.Contains("00-dead-000001.jsonl"));
            Assert.DoesNotContain(_harness.Problems, text => text.Contains("nicht erreichbar"));
            Assert.True(outbox.Online);
        }
        finally
        {
            File.SetAttributes(stuck, FileAttributes.Normal);
        }
    }

    private EventOutbox NewOutboxThatCannotRead(string name, Func<string, string, string[]>? list = null) =>
        _harness.NewOutbox(_harness.NewJournal(JournalAccess.Disk with
        {
            OpenRead = path => Path.GetFileName(path) == name
                ? throw new UnauthorizedAccessException("Access is denied.")
                : JournalAccess.Disk.OpenRead(path),
            List = list ?? JournalAccess.Disk.List,
        }));

    [Fact]
    public async Task Lasting_file_fault_is_reported_without_the_text_of_the_exception()
    {
        Seed("00-busy-000001.jsonl", Line(EventSamples.Create()));
        await using var outbox = NewOutboxThatCannotRead("00-busy-000001.jsonl");
        await outbox.FlushAsync(Ct);

        _harness.Time.Advance(TimeSpan.FromMinutes(2));
        await outbox.FlushAsync(Ct);

        Assert.Equal("Auf \"00-busy-000001.jsonl\" im Zwischenspeicher kann nicht zugegriffen werden. Floor Zero versucht es weiter.", Assert.Single(_harness.Problems));
    }

    [Fact]
    public async Task File_that_fails_and_then_vanishes_is_not_reported()
    {
        var path = Seed("00-busy-000001.jsonl", Line(EventSamples.Create()));
        await using var outbox = NewOutboxThatCannotRead("00-busy-000001.jsonl");
        await outbox.FlushAsync(Ct);

        File.Delete(path);
        _harness.Time.Advance(TimeSpan.FromMinutes(2));
        await outbox.FlushAsync(Ct);

        Assert.Empty(_harness.Problems);
    }

    [Fact]
    public async Task Listed_file_that_no_longer_exists_is_not_reported()
    {
        Directory.CreateDirectory(_harness.Folder);
        var gone = Path.Combine(_harness.Folder, "00-gone-000001.jsonl");
        await using var outbox = NewOutboxThatCannotRead("00-gone-000001.jsonl", (_, _) => [gone]);
        await outbox.FlushAsync(Ct);

        _harness.Time.Advance(TimeSpan.FromMinutes(2));
        await outbox.FlushAsync(Ct);

        Assert.Empty(_harness.Problems);
    }

    [Fact]
    public async Task File_that_keeps_failing_is_reported_once_after_a_minute()
    {
        Seed("00-busy-000001.jsonl", Line(EventSamples.Create()));
        await using var outbox = NewOutboxThatCannotRead("00-busy-000001.jsonl");
        await outbox.FlushAsync(Ct);
        _harness.Time.Advance(TimeSpan.FromSeconds(59));
        await outbox.FlushAsync(Ct);
        Assert.Empty(_harness.Problems);

        _harness.Time.Advance(TimeSpan.FromSeconds(1));
        await outbox.FlushAsync(Ct);
        await outbox.FlushAsync(Ct);

        Assert.Contains("00-busy-000001.jsonl", Assert.Single(_harness.Problems));
    }

    [Fact]
    public async Task A_successful_read_starts_the_patience_again()
    {
        Seed("00-busy-000001.jsonl", Line(EventSamples.Create()));
        var failing = true;
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");
        await using var outbox = _harness.NewOutbox(_harness.NewJournal(JournalAccess.Disk with
        {
            OpenRead = path => failing ? throw new UnauthorizedAccessException("Access is denied.") : JournalAccess.Disk.OpenRead(path),
        }));
        await outbox.FlushAsync(Ct);
        failing = false;
        await outbox.FlushAsync(Ct);

        failing = true;
        _harness.Time.Advance(TimeSpan.FromMinutes(2));
        await outbox.FlushAsync(Ct);

        Assert.DoesNotContain(_harness.Problems, text => text.Contains("00-busy-000001.jsonl"));
    }

    [Fact]
    public async Task Clock_that_is_set_back_does_not_hold_back_the_file_report()
    {
        Seed("00-busy-000001.jsonl", Line(EventSamples.Create()));
        await using var outbox = NewOutboxThatCannotRead("00-busy-000001.jsonl");
        await outbox.FlushAsync(Ct);

        _harness.Time.SetBack(TimeSpan.FromDays(1));
        _harness.Time.Advance(TimeSpan.FromMinutes(1));
        await outbox.FlushAsync(Ct);

        Assert.Single(_harness.Problems);
    }

    [Fact]
    public async Task Read_error_of_one_file_does_not_stop_the_flush()
    {
        Seed("00-busy-000001.jsonl", Line(EventSamples.Create(summary: "busy")));
        Seed("01-dead-000001.jsonl", Line(EventSamples.Create(summary: "other")));
        await using var outbox = NewOutboxThatCannotRead("00-busy-000001.jsonl");
        outbox.Post(EventSamples.Create(summary: "mine"));

        await outbox.FlushAsync(Ct);

        Assert.Equal(["mine", "other"], _harness.Writer.Stored.Select(e => e.Summary).Order());
        Assert.True(outbox.Online);
    }

    [Fact]
    public async Task Locked_foreign_file_is_reported_only_after_one_hour()
    {
        var path = Seed("00-live-000001.jsonl", Line(EventSamples.Create()));
        await using var holder = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        await using var outbox = _harness.NewOutbox();
        outbox.Post(EventSamples.Create(summary: "mine"));

        await outbox.FlushAsync(Ct);
        _harness.Time.Advance(TimeSpan.FromMinutes(59));
        await outbox.FlushAsync(Ct);
        Assert.Empty(_harness.Problems);

        _harness.Time.Advance(TimeSpan.FromMinutes(2));
        await outbox.FlushAsync(Ct);
        await outbox.FlushAsync(Ct);

        Assert.Equal("Die Datei \"00-live-000001.jsonl\" ist seit über einer Stunde durch ein anderes Programm gesperrt. Ihre Ereignisse werden gesendet, sobald sie frei ist.", Assert.Single(_harness.Problems));
        Assert.Contains(_harness.Writer.Stored, e => e.Summary == "mine");
        Assert.True(outbox.Online);
    }

    [Fact]
    public async Task Torn_line_is_reported_once_while_the_database_is_down()
    {
        Seed("dead-000001.jsonl", Line(EventSamples.Create()), "{\"Uid\":\"a");
        _harness.Writer.FailBeforeStoring = new TimeoutException("database down");
        await using var outbox = _harness.NewOutbox();

        for (var i = 0; i < 5; i++)
        {
            await outbox.FlushAsync(Ct);
        }

        Assert.Single(_harness.Problems, text => text.Contains("dead-000001.jsonl"));
    }

    [Fact]
    public async Task Line_without_fields_is_unreadable()
    {
        var good = EventSamples.Create();
        var path = Seed("dead-000001.jsonl", "{}", Line(good));
        await using var outbox = _harness.NewOutbox();

        await outbox.FlushAsync(Ct);

        Assert.Equal(good, Assert.Single(_harness.Writer.Stored));
        Assert.Equal("In der Datei \"dead-000001.jsonl\" sind Zeilen unlesbar. Sie werden übersprungen, der Rest wird gesendet.", Assert.Single(_harness.Problems));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task Young_empty_foreign_file_is_kept()
    {
        var path = Seed("00-new-000001.jsonl");
        File.SetLastWriteTimeUtc(path, _harness.Time.GetUtcNow().UtcDateTime.AddSeconds(-30));
        await using var outbox = _harness.NewOutbox();

        await outbox.FlushAsync(Ct);

        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task Old_empty_foreign_file_is_deleted()
    {
        var path = Seed("00-old-000001.jsonl");
        File.SetLastWriteTimeUtc(path, _harness.Time.GetUtcNow().UtcDateTime.AddMinutes(-2));
        await using var outbox = _harness.NewOutbox();

        await outbox.FlushAsync(Ct);

        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task Poison_does_not_block_when_the_rejected_folder_cannot_be_written()
    {
        Directory.CreateDirectory(_harness.Folder);
        await File.WriteAllTextAsync(Path.Combine(_harness.Folder, "rejected"), "a file where the folder should be", Ct);
        var poison = EventSamples.Create();
        _harness.Writer.Refuses = e => e.Uid == poison.Uid;
        await using var outbox = _harness.NewOutbox();
        outbox.Post(poison);
        outbox.Post(EventSamples.Create(summary: "good"));

        await outbox.FlushAsync(Ct);
        await outbox.FlushAsync(Ct);

        Assert.Contains(_harness.Writer.Stored, e => e.Summary == "good");
        Assert.Single(_harness.Problems, text => text.Contains(poison.Uid.ToString("N")));
        Assert.DoesNotContain(_harness.Problems, text => text.Contains("nicht erreichbar"));
    }
}
