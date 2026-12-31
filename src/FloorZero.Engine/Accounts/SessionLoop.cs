using System.Runtime.ExceptionServices;
using System.Threading.Channels;
using FloorZero.Core.Events;
using FloorZero.Engine.Claude;

namespace FloorZero.Engine.Accounts;

internal sealed class SessionLoop(
    ClaudeSession session, string model, SignedInAccount? account, RunMessages messages, Action<ClaudeEvent> onEvent, TimeProvider time, StuckLimits limits)
{
    private static readonly TimeSpan StopGrace = TimeSpan.FromSeconds(5);

    private readonly Channel<LoopSignal> _signals = Channel.CreateUnbounded<LoopSignal>();
    private StuckWatch _stuck = null!;
    private WorkWatch _work = null!;
    private OutgoingWork _outgoing = null!;

    public async Task<ProcessEnd> RunAsync(CancellationToken ct)
    {
        using var work = _work = new WorkWatch(messages, time, limits, () => Post(new DeadlineSignal()));
        using var stuck = _stuck = new StuckWatch(messages, work, time, limits, () => Post(new DeadlineSignal()));
        _outgoing = new OutgoingWork(session, () => Post(new SendDoneSignal()));
        using var attached = messages.Attach(() => Post(new WakeSignal()));
        using var watching = account?.Watch(() => Post(new WakeSignal()));
        using var outgoingStop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var pump = PumpAsync();
        ProcessEnd? end = null;
        ExceptionDispatchInfo? failure = null;
        try
        {
            end = await WatchAsync(outgoingStop.Token, ct);
        }
        catch (Exception exception)
        {
            failure = ExceptionDispatchInfo.Capture(exception);
        }

        // Also after a cancel or an error, what the process wrote until its end still counts
        await outgoingStop.CancelAsync();
        await session.StopAsync(end is TurnDone { Turn.IsError: false } or AccountLost { LimitMayFollow: true } ? StopGrace : TimeSpan.Zero);
        var rest = await DrainAsync();
        await pump;
        await _outgoing.EndAsync();
        end = await SettleAsync(end);
        foreach (var claudeEvent in rest)
        {
            try
            {
                onEvent(claudeEvent);
            }
            catch (Exception exception)
            {
                failure ??= ExceptionDispatchInfo.Capture(exception);
            }
        }

        failure?.Throw();
        return end!;
    }

    private void Post(LoopSignal signal) => _signals.Writer.TryWrite(signal);

    private async Task PumpAsync()
    {
        await foreach (var claudeEvent in session.Events.ReadAllAsync())
        {
            Post(new EventSignal(claudeEvent));
        }

        _signals.Writer.TryComplete();
    }

    private async Task<ProcessEnd> WatchAsync(CancellationToken sendToken, CancellationToken ct)
    {
        if (Flush(sendToken) is { } first)
        {
            return first;
        }

        await foreach (var signal in _signals.Reader.ReadAllAsync(ct))
        {
            var end = signal switch
            {
                EventSignal(var claudeEvent) => Handle(claudeEvent),
                WakeSignal => Flush(sendToken),
                DeadlineSignal => CheckStuck(sendToken) ?? CheckWork(),
                SendDoneSignal => SendDone(sendToken),
                _ => null,
            };
            if (end is not null)
            {
                return end;
            }

            _stuck.Arm();
            _work.Arm();
        }

        return new SessionLost();
    }

    // A lost account or process does not matter once the work is done
    private async Task<ProcessEnd?> SettleAsync(ProcessEnd? end)
    {
        var done = end switch
        {
            // A turn that only failed after the account was closed has not done the work
            AccountLost => _work.FinishedTurn is { IsError: false } turn ? turn : null,
            SessionLost => _work.FinishedTurn ?? await FailedExitAsync(),
            _ => null,
        };
        if (done is not null && messages.TryClose())
        {
            return new TurnDone(done);
        }

        return end is AccountLost lost ? lost with { ResultUnread = _work.TurnAwaitingResult is not null } : end;
    }

    // Exit code 1 only reports the failed turn, no further one follows
    private async Task<TurnEnded?> FailedExitAsync() =>
        _work.TurnAwaitingResult is { IsError: true } failed && await session.Exited == 1 ? failed : null;

    private TurnEnded? CloseIfDone() => _work.FinishedTurn is { } turn && messages.TryClose() ? turn : null;

    // The process was stopped, only what it already wrote still matters
    private async Task<List<ClaudeEvent>> DrainAsync()
    {
        var events = new List<ClaudeEvent>();
        await foreach (var signal in _signals.Reader.ReadAllAsync())
        {
            if (signal is EventSignal(var claudeEvent))
            {
                _ = Apply(claudeEvent);
                _work.See(claudeEvent);
                events.Add(claudeEvent);
            }
        }

        return events;
    }

    private ProcessEnd? Handle(ClaudeEvent claudeEvent)
    {
        var end = Apply(claudeEvent);
        // What closed the account does not count as work seen
        if (end is null)
        {
            _work.See(claudeEvent);
            if (claudeEvent is TurnEnded && CloseIfDone() is { } turn)
            {
                end = new TurnDone(turn);
            }
        }

        onEvent(claudeEvent);
        return end;
    }

    private ProcessEnd? CheckWork() =>
        _work.Overdue() is { } turn && messages.TryClose() ? new TurnDone(turn, _work.Running > 0) : null;

    // What every event does to the account and the messages, in the loop and in the drain
    private ProcessEnd? Apply(ClaudeEvent claudeEvent)
    {
        switch (claudeEvent)
        {
            case MessageQueued queued:
                messages.Queue(queued.MessageId);
                _stuck.Arrived();
                return null;
            case MessageAccepted accepted:
                messages.Accept(accepted.MessageId);
                _stuck.Arrived();
                return null;
            case LimitReported limit when account is not null:
                account.Report(limit);
                return account.StatusFor(model).Full ? new AccountLost() : null;
            case AccountUnusable unusable:
                return Lost(unusable);
            case TurnEnded { ApiErrorStatus: 429 } when account is not null:
                account.ReportRefused(model);
                return new AccountLost(LimitMayFollow: true);
            case TurnEnded { ApiErrorStatus: 401 }:
                return Lost(new AccountUnusable("authentication_failed"));
            default:
                return null;
        }
    }

    private AccountLost Lost(AccountUnusable unusable)
    {
        account?.Report(unusable);
        return new AccountLost(unusable.Error);
    }

    private ProcessEnd? SendDone(CancellationToken sendToken)
    {
        _outgoing.SendFinished();
        return Flush(sendToken);
    }

    // The account may have been closed by another run since the last look
    private ProcessEnd? Flush(CancellationToken sendToken)
    {
        if (account?.StatusFor(model) is { Full: true } or { Unusable: not null })
        {
            return new AccountLost();
        }

        if (_outgoing.Busy)
        {
            return null;
        }

        var batch = messages.TakeUnsent(time.GetUtcNow());
        if (batch.Count > 0)
        {
            _stuck.Arm();
            _outgoing.Send(batch, sendToken);
        }

        return null;
    }

    private ProcessEnd? CheckStuck(CancellationToken sendToken)
    {
        switch (_stuck.Check())
        {
            case StuckStep.Lost:
                return new SessionLost();
            case StuckStep.Interrupt:
                _outgoing.Interrupt(limits.InterruptWait, sendToken);
                return null;
            default:
                return null;
        }
    }
}
