namespace FloorZero.Engine.Accounts;

public sealed class AccountLease : IDisposable
{
    private Action? _release;

    internal AccountLease(Action release) => _release = release;

    public void Dispose() => Interlocked.Exchange(ref _release, null)?.Invoke();
}
