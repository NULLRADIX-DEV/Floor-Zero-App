using System.Runtime.CompilerServices;
using FloorZero.Host.App.Contracts;
using Microsoft.AspNetCore.SignalR;

namespace FloorZero.Host.App.Live;

public sealed class LiveHub(LivePump pump) : Hub
{
    public async IAsyncEnumerable<LiveBatch> Follow(Guid? epoch, long after, [EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var batch in pump.Follow(epoch, after).WithCancellation(ct)) yield return batch;
    }
}
