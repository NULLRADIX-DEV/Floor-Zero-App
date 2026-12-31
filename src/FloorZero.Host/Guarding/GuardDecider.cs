using System.Text.Json;
using FloorZero.Core.Guarding;
using FloorZero.Engine;

namespace FloorZero.Host.Guarding;

public sealed class GuardDecider(IApprovals approvals, Func<string, CancellationToken, Task<RepoVerdict>> repoCheck,
    Func<ToolRequest, GuardScope, GuardDecision>? rules = null, TimeSpan? checkLimit = null, TimeSpan? approvalLimit = null,
    PowerShellReader? powerShell = null)
{
    private const int Running = 4;
    private const int Waiting = 32;

    private static readonly TimeSpan CommitGrace = TimeSpan.FromSeconds(1);

    // With the grace they stay below the 15 s of the guard program
    private readonly TimeSpan _checkLimit = checkLimit ?? TimeSpan.FromSeconds(10);
    private readonly TimeSpan _approvalLimit = approvalLimit ?? TimeSpan.FromSeconds(3);
    private readonly Func<ToolRequest, GuardScope, GuardDecision> _rules = rules ?? GuardPolicy.Decide;
    private readonly SemaphoreSlim _slots = new(Running, Running);
    private int _pending;

    // Every failure is thrown, the caller denies it
    public async Task<GuardDecision> DecideAsync(Guid sessionId, ToolRequest request, GuardScope scope, HookStage stage, CancellationToken ct)
    {
        using var check = CancellationTokenSource.CreateLinkedTokenSource(ct);
        check.CancelAfter(_checkLimit);
        try
        {
            await EnterAsync(check.Token);
            Task work = Task.CompletedTask;
            try
            {
                request = await ReadAsync(request, check.Token);
                var judging = Task.Run(() => _rules(request, scope), CancellationToken.None);
                work = judging;
                var decision = await judging.WaitAsync(check.Token);
                if (decision.Verdict == Verdict.Deny) return decision;
                // An approval is used up only when nothing else stops the call
                if (await PushInspector.InspectAsync(request, repoCheck, check.Token) is { } stopped) return stopped;
                // The second stage decides, the first one only hands the call on to it
                if (stage == HookStage.PreToolUse) return decision with { Verdict = Verdict.AskCeo };
                if (decision.Verdict != Verdict.AskCeo) return decision;
                check.Token.ThrowIfCancellationRequested();
                return await AskAsync(sessionId, request, scope, decision, ct);
            }
            finally
            {
                // Abandoned work keeps its slot until it ends
                _ = work.ContinueWith(_ => Leave(), TaskScheduler.Default);
            }
        }
        catch (OperationCanceledException exception) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException("The guard took too long.", exception);
        }
    }

    // Each stage reads its own input, a command may change in between
    private async Task<ToolRequest> ReadAsync(ToolRequest request, CancellationToken ct) =>
        powerShell is not null && request.Tool == "PowerShell" && request.Input.ValueKind == JsonValueKind.Object
        && request.Input.TryGetProperty(ShellTools.Command, out var command) && command.ValueKind == JsonValueKind.String
            ? request with { PowerShell = await powerShell.ReadAsync(command.GetString()!, ct) }
            : request;

    private async Task<GuardDecision> AskAsync(Guid sessionId, ToolRequest request, GuardScope scope, GuardDecision decision, CancellationToken ct)
    {
        if (ApprovalSummary.Of(request, scope, decision) is not { } summary)
            return Decisions.Deny(decision.Rule, "Nimm das Geheimnis aus dem Befehl oder schreibe \"${NAME}\", sonst sieht der CEO nicht, was er freigibt.");

        var contents = ToolInspector.Inspect(request).PowerShell?.Files.Select(file => file.ContentHash).ToList() ?? [];
        var hash = CallHash.Of(sessionId, request.Tool, request.WorkingDirectory, request.Input, contents);
        using var late = CancellationTokenSource.CreateLinkedTokenSource(ct);
        late.CancelAfter(_approvalLimit);
        var token = late.Token;
        // A cancelled approval is not used up, a commit under way still gets its answer through
        var answer = await Task.Run(() => approvals.AskAsync(sessionId, hash, summary, decision.Kinds, token), token).WaitAsync(_approvalLimit + CommitGrace, ct);
        return answer switch
        {
            ApprovalAnswer.Granted => decision with { Verdict = Verdict.Allow, Reason = "Der CEO hat zugestimmt." },
            ApprovalAnswer.Refused => decision with { Verdict = Verdict.Deny, Reason = $"{RefusalTexts.Refused}. Such einen anderen Weg." },
            _ => decision with
            {
                Verdict = Verdict.Deny,
                Reason = $"{RefusalTexts.Halted}. Arbeite an etwas anderem weiter und wiederhole danach genau diesen Aufruf.",
            },
        };
    }

    private async Task EnterAsync(CancellationToken ct)
    {
        var entered = false;
        try
        {
            if (Interlocked.Increment(ref _pending) > Running + Waiting) throw new InvalidOperationException("The guard queue is full.");
            await _slots.WaitAsync(ct);
            entered = true;
        }
        finally
        {
            if (!entered) Interlocked.Decrement(ref _pending);
        }
    }

    private void Leave()
    {
        _slots.Release();
        Interlocked.Decrement(ref _pending);
    }
}
