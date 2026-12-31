using FloorZero.Core.Sessions;
using FloorZero.Data;
using FloorZero.Engine.Accounts;

namespace FloorZero.Host.Sessions;

// Brings the decisions of the CEO to one session, each one until Claude has read it
public sealed class SessionDecisions(ApprovalStore approvals, Guid sessionId, SessionWrites writes, Action<string> report)
{
    private readonly HashSet<Guid> _said = [];

    // Not said in this process yet
    public async Task<IReadOnlyList<OutgoingMessage>> NewAsync(CancellationToken ct) =>
        (await approvals.ListUntoldAsync(sessionId, ct)).Where(decided => _said.Add(decided.Id)).Select(Message).ToList();

    public async Task<bool> WaitingAsync(CancellationToken ct) =>
        await approvals.HasOpenAsync(sessionId, ct) || (await approvals.ListUntoldAsync(sessionId, ct)).Count > 0;

    public async Task TellAsync(SessionRunner runner, TimeSpan every, TimeProvider time, CancellationToken ct)
    {
        var reported = false;
        try
        {
            while (true)
            {
                await Task.Delay(every, time, ct);
                try
                {
                    foreach (var message in await NewAsync(ct))
                    {
                        await runner.SayAsync(message, ct);
                    }
                }
                // Whatever went wrong, the next look or the next run still finds the decision
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    if (!reported)
                    {
                        reported = true;
                        report($"Entscheidungen ließen sich nicht weitergeben, es wird weiter versucht. {Failure.Describe(exception)}");
                    }
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
    }

    private OutgoingMessage Message(DecidedApproval decided) => new(
        DecisionMessage.Of(decided.Granted, decided.Summary),
        () => writes.Add(ct => approvals.MarkToldAsync(decided.Id, ct)));
}
