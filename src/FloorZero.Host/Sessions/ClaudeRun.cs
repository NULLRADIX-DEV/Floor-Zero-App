using FloorZero.Core.Events;
using FloorZero.Core.Sessions;
using FloorZero.Engine.Accounts;
using FloorZero.Engine.Claude;

namespace FloorZero.Host.Sessions;

// How the run of claude ended and what was noticed on the way
public sealed record RunFacts(RunResult? Result, string? Violation, Exception? Failure, bool GuardLost, string ClaudeErrors);

// Runs claude for one session, watches the guard and hands in what arrives meanwhile
public sealed class ClaudeRun(
    HostContext host, SignedInAccount account, SessionScope scope, SessionFile file, SessionJournal journal, SessionDecisions decisions)
{
    private ClaudeSession? _claude;

    public async Task<RunFacts> RunAsync(IReadOnlyList<StoredLine> lines, bool continues, CeoInput? input, CancellationToken ct)
    {
        var watch = new GuardWatch(scope.Id, scope.Guard);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct, scope.GuardLost, scope.Hooks.Raised);
        // A finding of the repo is noted the moment it comes, as a failure of the guard is
        using var found = scope.Hooks.Raised.Register(() => Keep(new StoredEnding(SessionEnding.Held, scope.Hooks.Finding)));
        var runner = new SessionRunner(
            account,
            async (launch, token) =>
            {
                // The repo is looked at again before each process
                if (await scope.Hooks.BeforeStartAsync(token) is not null)
                {
                    await stop.CancelAsync();
                    token.ThrowIfCancellationRequested();
                }

                return _claude = await host.Start(launch, token);
            },
            host.ApiKeys, host.Time);
        string? violation = null;
        RunResult? result = null;
        Exception? failure = null;

        void Record(ClaudeEvent claudeEvent)
        {
            journal.Record(claudeEvent);
            if (violation is null && watch.Check(claudeEvent) is { } found)
            {
                violation = found;
                _ = stop.CancelAsync();
                // At once, nothing may resume this as if all was well
                Keep(new StoredEnding(SessionEnding.Held, found));
            }
        }

        try
        {
            List<OutgoingMessage> first =
            [
                .. await decisions.NewAsync(stop.Token),
                .. lines.Select(line => new OutgoingMessage(line.Text, () => file.Read(line.Id, _claude?.SessionId))),
                .. continues ? [new OutgoingMessage(SessionRunner.ContinueMessage)] : Array.Empty<OutgoingMessage>(),
            ];
            var run = runner.RunAsync(scope.Launch, first, Record, stop.Token);
            if (input is not null)
            {
                _ = Task.Run(() => input.ForwardAsync(runner, () => _claude?.SessionId), CancellationToken.None);
            }

            using var told = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            var telling = decisions.TellAsync(runner, host.ApprovalPoll, host.Time, told.Token);
            try
            {
                result = await run;
                // Before anything waits for the database
                var noted = violation ?? scope.Hooks.Finding;
                Keep(new StoredEnding(SessionTakeDown.Assumed(result, noted, ct), noted));
            }
            finally
            {
                await told.CancelAsync();
                await telling;
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        // Read before the guard is closed, closing it sets the same signal
        return new RunFacts(
            result, violation ?? scope.Hooks.Finding, failure, scope.GuardLost.IsCancellationRequested, _claude?.ErrorOutput ?? "");
    }

    // Also from the event loop, a disk that refuses must not stop the stopping
    private void Keep(StoredEnding ending)
    {
        try
        {
            file.KeepEnding(ending);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            host.Error.WriteLine($"Die Datei der Sitzung ließ sich nicht schreiben. {Failure.Describe(exception)}");
        }
    }
}
