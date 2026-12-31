using FloorZero.Core.Sessions;
using FloorZero.Data;
using FloorZero.Engine.Accounts;

namespace FloorZero.Host.Sessions;

// Takes a session down in one order, every step also after an error of the one before
public sealed class SessionTakeDown(HostContext host, SessionStore sessions, EventOutbox outbox, SessionFile file)
{
    private static readonly TimeSpan SaveLimit = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan StepLimit = TimeSpan.FromSeconds(20);

    public async Task<(SessionEnding Ending, RunFacts Facts)> RunAsync(
        SessionScope scope, RunFacts facts, SessionWrites writes, SessionDecisions decisions, CeoInput? input, CancellationToken ct)
    {
        host.Output.WriteLine("Der Stand wird gesichert, bitte warten.");
        // The file first: the steps after it may wait long for a database that hangs
        await KeepAsync(Assumed(facts.Result, facts.Violation, ct), facts.Violation);
        await StepAsync("Die Angaben zur Sitzung ließen sich nicht speichern.", StepLimit, writes.FlushAsync);
        // A look that fails must not count as none open
        var waiting = true;
        await StepAsync(
            "Offene Anfragen ließen sich nicht lesen.", StepLimit, async token => waiting = await decisions.WaitingAsync(token));
        var ending = facts.Violation is not null ? SessionEnding.Held : EndingOf(facts.Result, waiting, ct);
        await KeepAsync(ending, facts.Violation);

        var saved = await StepAsync(
            $"Die Arbeit ließ sich nicht sichern, sie liegt uncommittet in {scope.WorkFolder}. Bitte dort mit `git status` nach der Ursache sehen, dann `floorzero resume`.",
            SaveLimit, scope.SaveWorkAsync);
        await StepAsync("Das Protokoll ließ sich nicht senden.", StepLimit, FlushOutboxAsync);
        await StepAsync("Der Wächter ließ sich nicht beenden.", StepLimit, _ => scope.CloseGuardAsync());

        // A call the guard answered meanwhile may have found something in the repo
        if (facts.Violation is null && scope.Hooks.Finding is { } late)
        {
            facts = facts with { Violation = late };
            ending = SessionEnding.Held;
        }

        input?.Close();
        if (ending == SessionEnding.Finished)
        {
            // Unsaved work and unread lines keep the session open
            ending = !saved ? SessionEnding.Broken : file.Unread.Count > 0 ? SessionEnding.Interrupted : ending;
        }

        await KeepAsync(ending, facts.Violation);
        var written = await StepAsync(
            "Der Stand der Sitzung ließ sich nicht speichern.", StepLimit,
            token => sessions.EndAsync(
                scope.Id, SessionEndings.StateAfter(ending), facts.Violation, [.. file.Unread.Select(line => line.Text)], token));
        // Until the database knows the end, the file is the only truth
        if (written && ending == SessionEnding.Finished)
        {
            await StepAsync("Die Datei der Sitzung ließ sich nicht entfernen.", StepLimit, _ =>
            {
                file.Delete();
                return Task.CompletedTask;
            });
        }

        return (ending, facts);
    }

    // What holds until the open approvals have been looked at
    public static SessionEnding Assumed(RunResult? result, string? violation, CancellationToken ct) =>
        violation is not null ? SessionEnding.Held : EndingOf(result, waiting: true, ct);

    public async Task<bool> StepAsync(string failure, TimeSpan limit, Func<CancellationToken, Task> step)
    {
        using var own = new CancellationTokenSource(limit);
        try
        {
            await step(own.Token);
            return true;
        }
        catch (Exception exception)
        {
            host.Error.WriteLine($"{failure} {Failure.Describe(exception)}");
            return false;
        }
    }

    private static SessionEnding EndingOf(RunResult? result, bool waiting, CancellationToken ct) => result?.Outcome switch
    {
        RunOutcome.Finished => waiting ? SessionEnding.AwaitingCeo : SessionEnding.Finished,
        RunOutcome.Parked => SessionEnding.Waiting,
        RunOutcome.Failed => SessionEnding.Failed,
        _ => ct.IsCancellationRequested ? SessionEnding.Interrupted : SessionEnding.Broken,
    };

    private Task<bool> KeepAsync(SessionEnding ending, string? holdReason) => StepAsync(
        "Die Datei der Sitzung ließ sich nicht schreiben.", StepLimit, _ =>
        {
            file.KeepEnding(new StoredEnding(ending, holdReason));
            return Task.CompletedTask;
        });

    private async Task FlushOutboxAsync(CancellationToken ct)
    {
        try
        {
            await outbox.FlushAsync(ct);
        }
        // The outbox cancels on its own too, what is left stays on disk
        catch (OperationCanceledException)
        {
        }
    }
}
