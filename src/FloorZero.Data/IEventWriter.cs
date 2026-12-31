using FloorZero.Core.Events;

namespace FloorZero.Data;

public interface IEventWriter
{
    Task AppendAsync(IReadOnlyList<FloorEvent> events, CancellationToken ct);
}
