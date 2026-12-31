using System.Text;
using FloorZero.Core.Events;

namespace FloorZero.Data;

public static class EventBatches
{
    public const int MaxEvents = 100;
    public const int MaxBytes = 4 * 1024 * 1024;

    private const int RowOverhead = 256;

    public static IEnumerable<IReadOnlyList<FloorEvent>> Split(IReadOnlyList<FloorEvent> events)
    {
        var batch = new List<FloorEvent>();
        var bytes = 0;
        foreach (var floorEvent in events)
        {
            var size = Size(floorEvent);
            if (batch.Count > 0 && (batch.Count == MaxEvents || bytes + size >= MaxBytes))
            {
                yield return batch;
                batch = [];
                bytes = 0;
            }

            batch.Add(floorEvent);
            bytes += size;
        }

        if (batch.Count > 0) yield return batch;
    }

    private static int Size(FloorEvent e) =>
        RowOverhead + Encoding.UTF8.GetByteCount(e.Kind) + Encoding.UTF8.GetByteCount(e.Summary)
        + (e.Detail is null ? 0 : Encoding.UTF8.GetByteCount(e.Detail));
}
