using FloorZero.Core.Sessions;
using FloorZero.Data;
using FloorZero.Engine.Claude;
using FloorZero.Host.Sessions;

namespace FloorZero.Host.Commands;

public sealed class ResumeCommand(HostContext host)
{
    private static readonly TimeSpan SaveLimit = TimeSpan.FromSeconds(60);

    public async Task<int> RunAsync(ModelOptions options, CancellationToken ct)
    {
        await using var driver = new SessionDriver(host);
        var open = await driver.Sessions.ListOpenAsync(ct);
        if (open.Count == 0)
        {
            host.Output.WriteLine("Nichts fortzusetzen.");
        }

        var exit = ExitCodes.Done;
        foreach (var session in open)
        {
            if (ct.IsCancellationRequested)
            {
                break;
            }

            int code;
            try
            {
                code = await ResumeAsync(driver, session.Id, options, ct);
            }
            // One broken session does not keep the others waiting
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                code = Say(session.Id, Failure.Describe(exception), ExitCodes.Failed);
            }

            exit = ExitCodes.Worse(exit, code);
        }

        return exit;
    }

    private async Task<int> ResumeAsync(SessionDriver driver, Guid id, ModelOptions options, CancellationToken ct)
    {
        using var held = SessionLock.TryTake(id);
        if (held is null)
        {
            return Say(id, "läuft bereits.", ExitCodes.Done);
        }

        // The list is old by now, the sessions before this one took their time
        if (await driver.Sessions.FindAsync(id, ct) is not { } session)
        {
            return ExitCodes.Done;
        }

        var file = FileOf(session);
        var running = session.State == SessionState.Running;
        // A look at the approvals that failed leaves a finished session parked too
        if (file.Ending is { } ending && (running || ending.Ending == SessionEnding.AwaitingCeo))
        {
            if (file.Unread.Count == 0 && await HadFinishedAsync(driver, id, ending.Ending, ct))
            {
                var code = await FinishAsync(driver, session, ct);
                if (code == ExitCodes.Done)
                {
                    file.Delete();
                    held.Discard();
                }

                return code;
            }

            if (running)
            {
                // The run had ended, only the database does not know it
                var state = SessionEndings.StateAfter(ending.Ending == SessionEnding.Finished ? SessionEnding.Interrupted : ending.Ending);
                await driver.Sessions.EndAsync(id, state, ending.HoldReason, Texts(file), ct);
                session = (await driver.Sessions.FindAsync(id, ct))!;
            }
        }

        var outcome = await ContinueAsync(driver, session, file, options, ct);
        if (!file.Exists)
        {
            held.Discard();
        }

        return outcome;
    }

    // Approvals that could not be read at the end are looked at now
    private static async Task<bool> HadFinishedAsync(SessionDriver driver, Guid id, SessionEnding ending, CancellationToken ct) =>
        ending == SessionEnding.Finished
        || ending == SessionEnding.AwaitingCeo
        && !await driver.Approvals.HasOpenAsync(id, ct)
        && (await driver.Approvals.ListUntoldAsync(id, ct)).Count == 0;

    private async Task<int> ContinueAsync(
        SessionDriver driver, StoredSession session, SessionFile file, ModelOptions options, CancellationToken ct)
    {
        var claudeSessionId = file.ClaudeSessionId ?? session.ClaudeSessionId;
        var transcript = Transcript(claudeSessionId);
        var step = ResumeRule.Decide(new ResumeFacts(
            session.State, session.HoldReason, Directory.Exists(session.WorkFolder), claudeSessionId is not null,
            transcript is not null, file.Unread.Count > 0));
        switch (step.Action)
        {
            case ResumeAction.Skip:
                return ExitCodes.Done;
            case ResumeAction.StayHeld:
                return Say(session.Id, $"festgehalten: {step.Reason} (`floorzero release {session.Id}`)", ExitCodes.Parked);
            // Not stored, the next resume looks again
            case ResumeAction.Hold:
                var end = session.WorkFolder.Length == 0 ? $" `floorzero release {session.Id}` beendet sie." : "";
                return await ParkAsync(driver, session, file, step.Reason + end, ct);
        }

        if (session.State == SessionState.Parked && file.Unread.Count == 0
            && await driver.Approvals.HasOpenAsync(session.Id, ct)
            && (await driver.Approvals.ListUntoldAsync(session.Id, ct)).Count == 0)
        {
            return Say(session.Id, "Wartet auf den CEO: `floorzero approvals`.", ExitCodes.Parked);
        }

        if (!driver.IsAccountFree)
        {
            return await ParkAsync(driver, session, file, "das Konto ist voll oder belegt.", ct);
        }

        // The ending of the last run no longer counts
        file.KeepEnding(null);
        if (!await driver.Sessions.TryClaimAsync(session, ct))
        {
            return Say(session.Id, "wurde inzwischen übernommen.", ExitCodes.Done);
        }

        var model = new ModelOptions(options.Model ?? session.Model, options.MaxBudgetUsd ?? session.MaxBudgetUsd);
        SessionScope scope;
        try
        {
            scope = await SessionScope.ReopenAsync(host, session.Id, session.WorkFolder, model, transcript, ct);
        }
        catch (HostException exception)
        {
            return await ParkAsync(driver, session, file, exception.Message, ct);
        }

        Say(session.Id, $"wird in {session.WorkFolder} fortgesetzt.", ExitCodes.Done);
        foreach (var line in file.Unread.Where(line => line.Text.Contains("[entfernt]", StringComparison.Ordinal)))
        {
            host.Error.WriteLine($"Claude bekommt statt eines Geheimnisses [entfernt]: {line.Text}");
        }

        var continues = step.Action == ResumeAction.Continue;
        return SessionEndings.ExitCode(await driver.RunAsync(scope, file, file.Unread, continues, reader: null, ct));
    }

    // Claude had finished, what is left is saving and writing it down
    private async Task<int> FinishAsync(SessionDriver driver, StoredSession session, CancellationToken ct)
    {
        if (Directory.Exists(session.WorkFolder))
        {
            using var limit = new CancellationTokenSource(SaveLimit);
            try
            {
                await SessionScope.SaveAsync(host, session.Id, session.WorkFolder, limit.Token);
            }
            catch (Exception exception) when (exception is InvalidOperationException or IOException or OperationCanceledException)
            {
                return Say(session.Id, $"Die Arbeit ließ sich nicht sichern, sie liegt in {session.WorkFolder}.", ExitCodes.Failed);
            }
        }

        await driver.Sessions.EndAsync(session.Id, SessionState.Ended, null, [], ct);
        return Say(session.Id, "war schon fertig.", ExitCodes.Done);
    }

    private async Task<int> ParkAsync(SessionDriver driver, StoredSession session, SessionFile file, string reason, CancellationToken ct)
    {
        await driver.Sessions.EndAsync(session.Id, SessionState.Parked, null, Texts(file), ct);
        foreach (var line in file.Unread)
        {
            host.Output.WriteLine($"Noch nicht zugestellt: {line.Text}");
        }

        return Say(session.Id, $"bleibt geparkt: {reason}", ExitCodes.Parked);
    }

    private int Say(Guid id, string text, int code)
    {
        host.Output.WriteLine($"Sitzung {id}: {text}");
        return code;
    }

    // The file is ahead of the database, without one the row is all there is
    private static SessionFile FileOf(StoredSession session)
    {
        var file = SessionFile.Open(session.Id);
        if (!file.Exists)
        {
            file.Seed(session.Pending, session.ClaudeSessionId);
        }

        return file;
    }

    private static List<string> Texts(SessionFile file) => [.. file.Unread.Select(line => line.Text)];

    private string? Transcript(string? claudeSessionId) =>
        claudeSessionId is null ? null : TranscriptLocator.Find(host.Settings.Account.ConfigDirectory, claudeSessionId);
}
