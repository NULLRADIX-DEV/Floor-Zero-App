using System.Collections.Concurrent;
using FloorZero.Data;

namespace FloorZero.Tests.Support;

internal sealed class OutboxHarness : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly ConcurrentQueue<string> _problems = new();

    public FakeEventWriter Writer { get; } = new();

    public ManualTimeProvider Time { get; } = new();

    public string Folder => Path.Combine(_temp.Path, "outbox");

    public IReadOnlyList<string> Problems => _problems.ToArray();

    public void Dispose() => _temp.Dispose();

    public EventOutbox NewOutbox(string? folder = null, FakeEventWriter? writer = null) =>
        Watch(new EventOutbox(writer ?? Writer, folder ?? Folder, Time));

    public EventOutbox NewOutbox(OutboxJournal journal) => Watch(new EventOutbox(Writer, journal, Time));

    public OutboxJournal NewJournal(JournalAccess? access = null) => new(Folder, Time, access);

    public string BrokenFolder()
    {
        var path = Path.Combine(_temp.Path, "not-a-folder");
        File.WriteAllText(path, "a file where the outbox folder should be");
        return path;
    }

    private EventOutbox Watch(EventOutbox outbox)
    {
        outbox.Problem += _problems.Enqueue;
        return outbox;
    }
}
