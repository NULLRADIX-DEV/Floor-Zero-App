using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class EventOutboxRetryTests : IDisposable
{
    private readonly OutboxHarness _harness = new();
    private bool _deletable;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _harness.Dispose();

    private EventOutbox NewOutboxThatCannotDelete() => _harness.NewOutbox(_harness.NewJournal(JournalAccess.Disk with
    {
        Delete = path =>
        {
            if (!_deletable) throw new UnauthorizedAccessException("Access is denied.");
            File.Delete(path);
        },
    }));

    private static async Task FlushTenTimesAsync(EventOutbox outbox)
    {
        for (var i = 0; i < 10; i++)
        {
            await outbox.FlushAsync(Ct);
        }
    }

    [Fact]
    public async Task Sent_file_that_cannot_be_deleted_is_only_deleted_again()
    {
        await using var outbox = NewOutboxThatCannotDelete();
        outbox.Post(EventSamples.Create());

        await FlushTenTimesAsync(outbox);
        Assert.Equal(1, _harness.Writer.Received);

        _deletable = true;
        await outbox.FlushAsync(Ct);
        Assert.Empty(JournalFiles.Paths(_harness.Folder));
    }

    [Fact]
    public async Task Poison_event_in_an_undeletable_file_is_reported_once()
    {
        var poison = EventSamples.Create();
        _harness.Writer.Refuses = e => e.Uid == poison.Uid;
        await using var outbox = NewOutboxThatCannotDelete();
        outbox.Post(poison);

        await FlushTenTimesAsync(outbox);

        Assert.Single(_harness.Problems, text => text.Contains(poison.Uid.ToString("N")));
    }

    [Fact]
    public async Task Rejected_event_is_reported_once_while_its_file_is_kept()
    {
        var stuck = EventSamples.Create();
        var rejected = EventSamples.Create();
        Directory.CreateDirectory(Path.Combine(_harness.Folder, "rejected", $"{stuck.Uid:N}.json"));
        _harness.Writer.Refuses = e => e.Uid == stuck.Uid || e.Uid == rejected.Uid;
        await using var outbox = _harness.NewOutbox();
        outbox.Post(stuck);
        outbox.Post(rejected);
        await outbox.FlushAsync(Ct);

        _harness.Time.Advance(TimeSpan.FromSeconds(30));
        await outbox.FlushAsync(Ct);

        Assert.Single(_harness.Problems, text => text.Contains(rejected.Uid.ToString("N")));
    }

    [Fact]
    public async Task Event_that_already_lies_in_the_rejected_folder_is_not_reported_again()
    {
        var poison = EventSamples.Create();
        var rejected = Directory.CreateDirectory(Path.Combine(_harness.Folder, "rejected")).FullName;
        await File.WriteAllTextAsync(Path.Combine(rejected, $"{poison.Uid:N}.json"), "{}", Ct);
        _harness.Writer.Refuses = e => e.Uid == poison.Uid;
        await using var outbox = _harness.NewOutbox();
        outbox.Post(poison);

        await outbox.FlushAsync(Ct);

        Assert.Empty(_harness.Problems);
        Assert.Empty(JournalFiles.Paths(_harness.Folder));
    }

    [Fact]
    public async Task Move_after_a_failed_try_is_reported_although_a_file_was_left()
    {
        var poison = EventSamples.Create();
        var target = Path.Combine(_harness.Folder, "rejected", $"{poison.Uid:N}.json");
        Directory.CreateDirectory(target);
        _harness.Writer.Refuses = e => e.Uid == poison.Uid;
        await using var outbox = _harness.NewOutbox();
        outbox.Post(poison);
        await outbox.FlushAsync(Ct);
        Directory.Delete(target);
        await File.WriteAllTextAsync(target, "", Ct);

        _harness.Time.Advance(TimeSpan.FromSeconds(30));
        await outbox.FlushAsync(Ct);

        Assert.Single(_harness.Problems, text => text == $"Die Datenbank hat ein Ereignis abgelehnt. Es liegt jetzt im Ordner \"rejected\" und wird nicht erneut gesendet. (Ereignis {poison.Uid:N})");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Kept_event_is_tried_again_only_after_a_backoff(bool inMemory)
    {
        var folder = inMemory ? _harness.BrokenFolder() : _harness.Folder;
        if (!inMemory)
        {
            Directory.CreateDirectory(folder);
            await File.WriteAllTextAsync(Path.Combine(folder, "rejected"), "a file where the folder should be", Ct);
        }

        _harness.Writer.Refuses = _ => true;
        await using var outbox = _harness.NewOutbox(folder);
        outbox.Post(EventSamples.Create());

        await FlushTenTimesAsync(outbox);
        Assert.Equal(3, _harness.Writer.Calls);

        _harness.Time.Advance(TimeSpan.FromSeconds(30));
        await outbox.FlushAsync(Ct);
        Assert.Equal(6, _harness.Writer.Calls);
        Assert.Single(_harness.Problems, text => text.Contains("nicht beiseitelegen"));
    }
}
