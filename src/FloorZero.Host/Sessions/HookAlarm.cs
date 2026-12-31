namespace FloorZero.Host.Sessions;

// Keeps what the repo itself brought, a moment on the disk is forgotten again
public sealed class HookAlarm(ForeignHooks hooks)
{
    private readonly CancellationTokenSource _raised = new();
    private readonly Lock _lock = new();
    private string? _finding;

    public CancellationToken Raised => _raised.Token;

    public string? Finding
    {
        get
        {
            lock (_lock)
            {
                return _finding;
            }
        }
    }

    // Null when the call may go on to the rules
    public string? Check()
    {
        if (Finding is { } kept)
        {
            return kept;
        }

        return hooks.Find() switch
        {
            null => null,
            { Lasting: true } found => Raise(found.Text),
            { } found => $"{found.Text} Der Aufruf wurde abgelehnt, er kann wiederholt werden.",
        };
    }

    // A moment on the disk that does not pass refuses the start and holds nothing
    public async Task<string?> BeforeStartAsync(CancellationToken ct)
    {
        if (Finding is { } kept)
        {
            return kept;
        }

        return await hooks.FindSettledAsync(ct) switch
        {
            null => null,
            { Lasting: true } found => Raise(found.Text),
            { } found => throw new HostException($"{found.Text} Claude wurde deshalb nicht gestartet."),
        };
    }

    private string Raise(string text)
    {
        lock (_lock)
        {
            if (_finding is null)
            {
                _finding = $"{text} Die Sitzung wurde angehalten.";
                // Not on the thread of the guard call
                _ = _raised.CancelAsync();
            }

            return _finding;
        }
    }
}
