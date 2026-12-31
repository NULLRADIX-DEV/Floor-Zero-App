using FloorZero.Core.Events;

namespace FloorZero.Data;

internal sealed class EventSender(IEventWriter writer, Func<FloorEvent, bool> reject)
{
    private const int TriesPerEvent = 3;

    public async Task<IReadOnlyList<FloorEvent>> SendAsync(IReadOnlyList<FloorEvent> events, CancellationToken ct)
    {
        var kept = new List<FloorEvent>();
        await SendAsync(events, kept, ct);
        return kept;
    }

    private async Task SendAsync(IReadOnlyList<FloorEvent> events, List<FloorEvent> kept, CancellationToken ct)
    {
        switch (events.Count)
        {
            case 0:
                return;
            case 1:
                await SendOneAsync(events[0], kept, ct);
                return;
        }

        try
        {
            await writer.AppendAsync(events, ct).WaitAsync(ct);
        }
        catch (EventRejectedException)
        {
            var half = events.Count / 2;
            await SendAsync(events.Take(half).ToList(), kept, ct);
            await SendAsync(events.Skip(half).ToList(), kept, ct);
        }
    }

    private async Task SendOneAsync(FloorEvent floorEvent, List<FloorEvent> kept, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await writer.AppendAsync([floorEvent], ct).WaitAsync(ct);
                return;
            }
            catch (EventRejectedException)
            {
                if (attempt < TriesPerEvent) continue;
                if (!reject(floorEvent)) kept.Add(floorEvent);
                return;
            }
        }
    }
}
