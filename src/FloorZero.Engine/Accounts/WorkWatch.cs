using FloorZero.Core.Events;

namespace FloorZero.Engine.Accounts;

// Knows whether work is left after a turn, only used from the loop thread
internal sealed class WorkWatch : IDisposable
{
    private readonly RunMessages _messages;
    private readonly TimeProvider _time;
    private readonly StuckLimits _limits;
    private readonly DeadlineTimer _timer;
    private TurnEnded? _lastTurn;
    private bool _inTurn;
    private bool _resultUnread;
    private DateTimeOffset _lastEventAt;

    public WorkWatch(RunMessages messages, TimeProvider time, StuckLimits limits, Action onDeadline)
    {
        (_messages, _time, _limits) = (messages, time, limits);
        _timer = new DeadlineTimer(time, onDeadline);
    }

    public int Running { get; private set; }

    // Is the work done: the turn that ends the run, if nothing is left to do
    public TurnEnded? FinishedTurn => TurnAwaitingResult is null ? IdleTurn : null;

    // The last turn, while the one that reads the result of a finished task may still start
    public TurnEnded? TurnAwaitingResult => _resultUnread && _time.GetUtcNow() < _lastEventAt + _limits.QuietWait ? IdleTurn : null;

    // Nothing is open: no turn runs, no task and no message waits
    private TurnEnded? IdleTurn => Running == 0 && _messages.AllAccepted ? EndedTurn : null;

    private TurnEnded? EndedTurn => _inTurn ? null : _lastTurn;

    // Since when no turn is running
    public DateTimeOffset? IdleSince => _inTurn ? null : _lastEventAt;

    public void See(ClaudeEvent claudeEvent)
    {
        _lastEventAt = _time.GetUtcNow();
        switch (claudeEvent)
        {
            // Sent before every turn
            case SessionStarted:
                _inTurn = true;
                break;
            case TurnEnded turn:
                (_inTurn, _lastTurn, _resultUnread) = (false, turn, false);
                break;
            case BackgroundTasksChanged tasks:
                Running = tasks.Running;
                _resultUnread |= Running == 0;
                break;
        }
    }

    // The last turn, when nothing happened for too long after it, also with programs still running
    public TurnEnded? Overdue() => Due() is { } due && _time.GetUtcNow() >= due ? (Running > 0 ? EndedTurn : FinishedTurn) : null;

    public void Arm() => _timer.Arm(Due());

    public void Dispose() => _timer.Dispose();

    private DateTimeOffset? Due()
    {
        // A silent turn means Claude or a tool works
        if (EndedTurn is null || !_messages.AllAccepted)
        {
            return null;
        }

        return _lastEventAt + (Running > 0 ? _limits.TasksWait : _limits.QuietWait);
    }
}
