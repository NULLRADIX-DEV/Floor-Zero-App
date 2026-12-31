using FloorZero.Core.Events;
using FloorZero.Engine.Claude;

namespace FloorZero.Engine.Accounts;

internal sealed class SessionRun(
    SignedInAccount account,
    Func<ClaudeLaunch, CancellationToken, Task<ClaudeSession>> start,
    ApiKeyStore keys,
    TimeProvider time,
    StuckLimits limits,
    ClaudeLaunch template,
    RunMessages messages,
    Action<ClaudeEvent> onEvent)
{
    private readonly CrashBudget _crashes = new(time);
    private readonly RunState _state = new(messages, account.Account.ConfigDirectory);

    public async Task<RunResult> RunAsync(CancellationToken ct)
    {
        var finish = new FinishRun(account, keys, time, template, messages, _state, RunProcessAsync);
        var (resume, intro) = (template.ResumeFrom, (string?)null);
        var resultUnread = false;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            using var lease = account.TryLease(template.Model);
            if (lease is null)
            {
                return await finish.RunAsync(resultUnread, ct);
            }

            messages.Rebase(intro);
            var launch = template with { ConfigDirectory = account.Account.ConfigDirectory, ResumeFrom = resume };
            var accepted = messages.AcceptedCount;
            var end = await RunProcessAsync(launch, account, ct);
            // A process that took nothing has not read the result either
            resultUnread = end is AccountLost { ResultUnread: true } || (resultUnread && messages.AcceptedCount == accepted);
            if (end is TurnDone done)
            {
                return _state.Result(done.Turn.IsError ? RunOutcome.Failed : RunOutcome.Finished, done.Text, null);
            }

            if (end is SessionLost && !_crashes.TryUse())
            {
                return _state.Result(RunOutcome.Failed, RunTexts.TooManyCrashes, null);
            }

            if (_state.Transcript is null && messages.Worked)
            {
                return _state.Result(RunOutcome.Failed, RunTexts.MissingTranscript(_state.SessionId), null);
            }

            (resume, intro) = _state.Transcript is null ? (template.ResumeFrom, null) : (_state.Transcript, RunTexts.Continue);
        }
    }

    private async Task<ProcessEnd> RunProcessAsync(ClaudeLaunch launch, SignedInAccount? payer, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await using var session = await start(launch, ct);
        var end = await new SessionLoop(session, launch.Model, payer, messages, onEvent, time, limits).RunAsync(ct);
        _state.Ended(session, launch.ResumeFrom);
        return end;
    }
}
