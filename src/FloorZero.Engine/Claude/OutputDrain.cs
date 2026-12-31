namespace FloorZero.Engine.Claude;

internal sealed class OutputDrain(TimeSpan idle, TimeSpan total, CancellationTokenSource cancel, TimeProvider time)
{
    private long _lastDataTicks = time.GetTimestamp();

    public void MarkData() => Volatile.Write(ref _lastDataTicks, time.GetTimestamp());

    // A grandchild can keep the pipes open after Claude is gone: stop at the idle limit or the total limit, whichever comes first
    public async Task WaitAsync(Task drained)
    {
        var started = time.GetTimestamp();
        MarkData();
        while (!drained.IsCompleted)
        {
            var remaining = Min(idle - time.GetElapsedTime(Volatile.Read(ref _lastDataTicks)), total - time.GetElapsedTime(started));
            if (remaining <= TimeSpan.Zero)
            {
                await cancel.CancelAsync();
                break;
            }

            await Task.WhenAny(drained, Task.Delay(remaining, time));
        }

        await drained;
    }

    private static TimeSpan Min(TimeSpan first, TimeSpan second) => first < second ? first : second;
}
