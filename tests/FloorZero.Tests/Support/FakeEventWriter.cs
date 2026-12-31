using FloorZero.Core.Events;
using FloorZero.Data;

namespace FloorZero.Tests.Support;

public sealed class FakeEventWriter : IEventWriter
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, FloorEvent> _stored = [];
    private int _calls;
    private int _received;

    public Exception? FailBeforeStoring { get; set; }

    public Exception? FailAfterStoring { get; set; }

    public Func<FloorEvent, bool>? Refuses { get; set; }

    public TaskCompletionSource? Gate { get; set; }

    public Action? OnAppend { get; set; }

    public int Calls => Volatile.Read(ref _calls);

    public int Received => Volatile.Read(ref _received);

    public IReadOnlyCollection<FloorEvent> Stored
    {
        get
        {
            lock (_gate)
            {
                return _stored.Values.ToList();
            }
        }
    }

    public async Task AppendAsync(IReadOnlyList<FloorEvent> events, CancellationToken ct)
    {
        Interlocked.Increment(ref _calls);
        if (Gate is { } gate) await gate.Task;
        OnAppend?.Invoke();
        if (FailBeforeStoring is { } before) throw before;
        if (Refuses is { } refuses && events.Any(refuses)) throw new EventRejectedException(new InvalidOperationException("refused"));

        lock (_gate)
        {
            _received += events.Count;
            foreach (var floorEvent in events)
            {
                _stored.TryAdd(floorEvent.Uid, floorEvent);
            }
        }

        if (FailAfterStoring is { } after) throw after;
    }
}
