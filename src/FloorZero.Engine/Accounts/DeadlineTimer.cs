namespace FloorZero.Engine.Accounts;

// One shot at a moment, silent without one
internal sealed class DeadlineTimer(TimeProvider time, Action onDeadline) : IDisposable
{
    private readonly ITimer _timer = time.CreateTimer(_ => onDeadline(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

    public void Arm(DateTimeOffset? due)
    {
        var wait = due is { } at ? TimeSpan.FromTicks(Math.Max((at - time.GetUtcNow()).Ticks, 0)) : Timeout.InfiniteTimeSpan;
        _timer.Change(wait, Timeout.InfiniteTimeSpan);
    }

    public void Dispose() => _timer.Dispose();
}
