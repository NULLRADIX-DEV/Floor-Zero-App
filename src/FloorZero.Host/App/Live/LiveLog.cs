using FloorZero.Host.App.Contracts;

namespace FloorZero.Host.App.Live;

// Numbers every change and joins readers, both under one lock, so nothing fits in between
public sealed class LiveLog(int capacity = 2000, int readerCapacity = 500, int byteCapacity = 16 * 1024 * 1024)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Dictionary<string, object>> _sections = [];
    private readonly Queue<(LiveBatch Batch, int Bytes)> _steps = [];
    private readonly List<LiveReader> _readers = [];
    private Guid _epoch = Guid.NewGuid();
    private long _seq;
    private long _keptBytes;

    public bool HasReaders
    {
        get
        {
            lock (_lock)
            {
                return _readers.Count > 0;
            }
        }
    }

    // Only a section keeps its items for a fresh start
    public void Publish(LiveChange change, bool keeps, int bytes = 0)
    {
        lock (_lock)
        {
            if (keeps) Keep(change);
            var step = new LiveBatch(_epoch, ++_seq, Fresh: false, [change]);
            _steps.Enqueue((step, bytes));
            _keptBytes += bytes;
            while (_steps.Count > capacity || _keptBytes > byteCapacity) _keptBytes -= _steps.Dequeue().Bytes;
            _readers.RemoveAll(reader => !reader.TryTell(step, bytes));
        }
    }

    public LiveReader Follow(Guid? epoch, long after)
    {
        lock (_lock)
        {
            var reader = new LiveReader(epoch == _epoch && Holds(after) ? StepsAfter(after) : [FreshStart()], readerCapacity, byteCapacity, Leave);
            _readers.Add(reader);
            return reader;
        }
    }

    // False while somebody reads
    public bool StartOver()
    {
        lock (_lock)
        {
            if (_readers.Count > 0) return false;
            _sections.Clear();
            _steps.Clear();
            _keptBytes = 0;
            (_epoch, _seq) = (Guid.NewGuid(), 0);
            return true;
        }
    }

    private bool Holds(long after) => after >= _seq - _steps.Count && after <= _seq;

    // An empty batch tells the window that nothing is missing
    private IReadOnlyList<LiveBatch> StepsAfter(long after) =>
        after == _seq ? [new LiveBatch(_epoch, _seq, Fresh: false, [])] : [.. _steps.Select(step => step.Batch).Where(batch => batch.Seq > after)];

    private LiveBatch FreshStart() =>
        new(_epoch, _seq, Fresh: true, [.. _sections.Select(section => new LiveChange(section.Key, [.. section.Value.Values], []))]);

    private void Keep(LiveChange change)
    {
        if (change.Removed is null)
        {
            _sections.Remove(change.Name);
            return;
        }

        if (!_sections.TryGetValue(change.Name, out var items)) _sections[change.Name] = items = [];
        foreach (var item in change.Items) items[((ILiveItem)item).Key] = item;
        foreach (var key in change.Removed) items.Remove(key);
    }

    private void Leave(LiveReader reader)
    {
        lock (_lock)
        {
            _readers.Remove(reader);
        }
    }
}
