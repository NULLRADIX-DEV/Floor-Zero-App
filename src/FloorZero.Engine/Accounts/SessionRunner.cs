using FloorZero.Core.Events;
using FloorZero.Engine.Claude;

namespace FloorZero.Engine.Accounts;

public sealed class SessionRunner(
    SignedInAccount account,
    Func<ClaudeLaunch, CancellationToken, Task<ClaudeSession>> start,
    ApiKeyStore keys,
    TimeProvider time,
    StuckLimits? limits = null)
{
    private RunMessages? _messages;

    public IReadOnlyList<string> Undelivered { get; private set; } = [];

    public const string ContinueMessage = RunTexts.Continue;

    public Task<RunResult> RunAsync(ClaudeLaunch template, string message, Action<ClaudeEvent> onEvent, CancellationToken ct) =>
        RunAsync(template, [message], onEvent, ct);

    public async Task<RunResult> RunAsync(
        ClaudeLaunch template, IReadOnlyList<OutgoingMessage> first, Action<ClaudeEvent> onEvent, CancellationToken ct)
    {
        if (template.ApiKey is not null)
        {
            throw new ArgumentException("Only the finishing run sets an API key", nameof(template));
        }

        var messages = new RunMessages(first);
        if (Interlocked.CompareExchange(ref _messages, messages, null) is not null)
        {
            throw new InvalidOperationException("A run is already active");
        }

        Undelivered = [];
        try
        {
            return await new SessionRun(account, start, keys, time, limits ?? StuckLimits.Default, template, messages, onEvent).RunAsync(ct);
        }
        finally
        {
            Undelivered = messages.Close();
            Interlocked.Exchange(ref _messages, null);
        }
    }

    public Task SayAsync(OutgoingMessage message, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        (Volatile.Read(ref _messages) ?? throw new InvalidOperationException("No run is active")).Add(message);
        return Task.CompletedTask;
    }
}
