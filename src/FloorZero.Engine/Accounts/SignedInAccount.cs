using FloorZero.Core.Events;

namespace FloorZero.Engine.Accounts;

// The one account all sessions run on, a full one rests until its limit is reset
public sealed class SignedInAccount(ClaudeAccount account, TimeProvider time)
{
    private readonly Lock _lock = new();
    private readonly LimitWindows _windows = new();
    private readonly List<Action> _watchers = [];
    private int _running;
    private string? _unusable;

    public ClaudeAccount Account => account;

    public AccountStatus StatusFor(string? model = null)
    {
        lock (_lock)
        {
            return Describe(model);
        }
    }

    public AccountLease? TryLease(string? model = null)
    {
        lock (_lock)
        {
            if (Describe(model) is { Unusable: not null } or { Full: true } || _running >= account.MaxParallel)
            {
                return null;
            }

            _running++;
            return new AccountLease(Release);
        }
    }

    // The callback runs when the account turns full for any model or unusable, so running sessions can stop
    public IDisposable Watch(Action onClosed)
    {
        lock (_lock)
        {
            _watchers.Add(onClosed);
        }

        return new Watcher(() =>
        {
            lock (_lock)
            {
                _watchers.Remove(onClosed);
            }
        });
    }

    public void Report(LimitReported limit) => Change(() => _windows.Update(limit, time.GetUtcNow()));

    public void ReportRefused(string? model = null) => Change(() => _windows.Refuse(time.GetUtcNow(), model));

    public void Report(AccountUnusable reason) => Change(() => _unusable = reason.Error);

    public void Restore()
    {
        lock (_lock)
        {
            _unusable = null;
        }
    }

    private void Change(Action change)
    {
        List<Action> callbacks;
        lock (_lock)
        {
            change();
            callbacks = Describe(null) is { Unusable: not null } or { Full: true } ? [.. _watchers] : [];
        }

        callbacks.ForEach(callback => callback());
    }

    private void Release()
    {
        lock (_lock)
        {
            _running--;
        }
    }

    private AccountStatus Describe(string? model)
    {
        var now = time.GetUtcNow();
        var fullUntil = _windows.FullUntil(now, model);
        return new AccountStatus(
            _windows.Utilization(now, model), fullUntil, fullUntil is not null, _running, _unusable, _windows.IsOnlyGuessedFull(now, model), _windows.HasOverage(now));
    }

    private sealed class Watcher(Action release) : IDisposable
    {
        public void Dispose() => release();
    }
}
