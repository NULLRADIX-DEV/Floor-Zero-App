using System.Threading.Channels;
using FloorZero.Host.App.Contracts;

namespace FloorZero.Host.App.Live;

public sealed class LiveReader : IAsyncEnumerable<LiveBatch>
{
    private readonly IReadOnlyList<LiveBatch> _first;
    private readonly Channel<(LiveBatch Batch, int Bytes)> _live;
    private readonly int _byteCapacity;
    private readonly Action<LiveReader> _leave;
    private long _waitingBytes;

    internal LiveReader(IReadOnlyList<LiveBatch> first, int capacity, int byteCapacity, Action<LiveReader> leave) =>
        (_first, _live, _byteCapacity, _leave) = (first, Channel.CreateBounded<(LiveBatch, int)>(capacity), byteCapacity, leave);

    public async IAsyncEnumerator<LiveBatch> GetAsyncEnumerator(CancellationToken ct = default)
    {
        try
        {
            foreach (var batch in _first) yield return batch;
            await foreach (var (batch, bytes) in _live.Reader.ReadAllAsync(ct))
            {
                Interlocked.Add(ref _waitingBytes, -bytes);
                yield return batch;
            }
        }
        finally
        {
            _leave(this);
        }
    }

    // False once the reader is cut off, it still gets what it holds and then the error
    internal bool TryTell(LiveBatch batch, int bytes)
    {
        // One step alone may have any size, or it could never be delivered
        var waiting = Interlocked.Read(ref _waitingBytes);
        if (waiting == 0 || waiting + bytes <= _byteCapacity)
        {
            Interlocked.Add(ref _waitingBytes, bytes);
            if (_live.Writer.TryWrite((batch, bytes))) return true;
        }

        _live.Writer.TryComplete(new TooSlowException());
        return false;
    }
}
