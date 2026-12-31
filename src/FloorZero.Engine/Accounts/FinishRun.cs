using FloorZero.Engine.Claude;

namespace FloorZero.Engine.Accounts;

// The account is not free: park, or spend money on one last run when it is full
internal sealed class FinishRun(
    SignedInAccount account,
    ApiKeyStore keys,
    TimeProvider time,
    ClaudeLaunch template,
    RunMessages messages,
    RunState state,
    Func<ClaudeLaunch, SignedInAccount?, CancellationToken, Task<ProcessEnd>> runProcess)
{
    private const decimal BudgetUsd = 5;

    public async Task<RunResult> RunAsync(bool resultUnread, CancellationToken ct)
    {
        var status = account.StatusFor(template.Model);
        if (status.Unusable is { } error)
        {
            return state.Result(RunOutcome.Failed, RunTexts.Unusable(error), null);
        }

        // A busy account frees up at an unknown time and may take the work
        if (!status.Full)
        {
            return state.Result(RunOutcome.Parked, RunTexts.Busy, null);
        }

        var extraCost = status.Overage ? RunTexts.ExtraCost(status.ResetsAt!.Value, time) : null;
        // Reading the result of a task is not worth money
        if (!messages.Worked || resultUnread)
        {
            return Parked(extraCost ?? RunTexts.Full);
        }

        var (key, unreadable) = ReadKey();
        // A guess or an overage is no reason to spend money
        if (status.Guessed)
        {
            return Parked(extraCost is null ? RunTexts.Full : key is not null ? $"{extraCost} {RunTexts.KeyNotUsed}" : extraCost);
        }

        if (unreadable)
        {
            return Parked(extraCost is null ? RunTexts.KeyUnreadable : $"{extraCost} {RunTexts.KeyNotReadable}");
        }

        return key is null ? Parked(extraCost ?? RunTexts.FullWithoutKey) : await FinishAsync(key, ct);
    }

    private (string? Key, bool Unreadable) ReadKey()
    {
        try
        {
            return (keys.Read(), false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return (null, true);
        }
    }

    // Costs money, so exactly one process and no retry
    private async Task<RunResult> FinishAsync(string key, CancellationToken ct)
    {
        if (state.Transcript is null)
        {
            return state.Result(RunOutcome.Failed, RunTexts.MissingTranscript(state.SessionId), null);
        }

        messages.Rebase(RunTexts.Finish);
        var launch = template with { ConfigDirectory = account.Account.ConfigDirectory, ResumeFrom = state.Transcript, ApiKey = key, MaxBudgetUsd = BudgetUsd };
        try
        {
            var end = await runProcess(launch, null, ct);
            return Parked(end switch
            {
                TurnDone done => done.Text,
                AccountLost { Error: { } error } => RunTexts.KeyRefused(error),
                _ => RunTexts.FinishingEnded,
            });
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            return Parked(RunTexts.FinishFailed(exception.GetType().Name));
        }
    }

    private RunResult Parked(string text) => state.Result(RunOutcome.Parked, text, account.StatusFor(template.Model).ResetsAt);
}
