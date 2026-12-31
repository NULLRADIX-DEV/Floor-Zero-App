namespace FloorZero.Engine.Accounts;

internal enum StuckStep
{
    Wait,
    Interrupt,
    Lost,
}

// Only used from the loop thread
internal sealed class StuckWatch : IDisposable
{
    private readonly RunMessages _messages;
    private readonly TimeProvider _time;
    private readonly StuckLimits _limits;
    private readonly WorkWatch _work;
    private readonly DeadlineTimer _timer;
    private bool _interrupted;
    private DateTimeOffset _interruptedAt;

    public StuckWatch(RunMessages messages, WorkWatch work, TimeProvider time, StuckLimits limits, Action onDeadline)
    {
        (_messages, _work, _time, _limits) = (messages, work, time, limits);
        _timer = new DeadlineTimer(time, onDeadline);
    }

    public void Arrived() => _interrupted = false;

    public StuckStep Check()
    {
        if (Due() is not { } due || _time.GetUtcNow() < due)
        {
            return StuckStep.Wait;
        }

        if (_interrupted)
        {
            return StuckStep.Lost;
        }

        (_interrupted, _interruptedAt) = (true, _time.GetUtcNow());
        return StuckStep.Interrupt;
    }

    public void Arm() => _timer.Arm(Due());

    public void Dispose() => _timer.Dispose();

    private DateTimeOffset? Due() =>
        _messages.OldestWaitingSince(_work.IdleSince) is { } since ? (_interrupted ? _interruptedAt + _limits.InterruptWait : since + _limits.AcceptWait) : null;
}
