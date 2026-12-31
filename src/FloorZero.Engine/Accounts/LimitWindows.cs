using FloorZero.Core.Events;

namespace FloorZero.Engine.Accounts;

internal sealed class LimitWindows
{
    private static readonly TimeSpan UnknownReset = TimeSpan.FromMinutes(15);

    // Each new start would be billed again
    private static readonly TimeSpan UnknownOverageReset = TimeSpan.FromHours(24);

    private readonly Dictionary<string, Window> _windows = [];

    // One guess per refused model, "" without a model
    private readonly Dictionary<string, DateTimeOffset> _guesses = [];

    // A guess without a limit event closes every model, an event that names a time replaces it
    public void Refuse(DateTimeOffset now, string? model)
    {
        var key = model ?? "";
        if (!Active(now, model).Any(window => window.Full) && !(_guesses.TryGetValue(key, out var until) && until > now))
        {
            _guesses[key] = now + UnknownReset;
        }
    }

    // Full without a confirmed refusal, no reason to spend money
    public bool IsOnlyGuessedFull(DateTimeOffset now, string? model) =>
        FullUntil(now, model) is not null
        && !_windows.Any(entry => entry.Value.Rejected && entry.Value.IsActive(now) && ModelWindow.SurelyAppliesTo(entry.Key, model));

    public void Update(LimitReported limit, DateTimeOffset now)
    {
        var rejected = limit.Status == "rejected";
        var full = rejected || limit.UsesOverage;
        var named = limit.ResetsAt > now;
        var end = full && !named ? now + (limit.UsesOverage ? UnknownOverageReset : UnknownReset) : limit.ResetsAt;
        var key = limit.Window ?? "";
        if (named)
        {
            NameOverageEnd(key, limit, now);
        }

        if (full && named)
        {
            // Only a limit of the refused model explains the refusal
            foreach (var refused in _guesses.Keys.Where(model => limit.UsesOverage || ModelWindow.AppliesTo(key, model)).ToList())
            {
                _guesses.Remove(refused);
            }
        }

        var current = _windows.GetValueOrDefault(key);
        var stillFull = current is { Full: true } && current.End > now;
        if (limit.UsesOverage && !named && stillFull && current is { Overage: true, Untimed: false })
        {
            end = current.End;
        }

        // A full window stays full until its end, only a later reset replaces it
        if (stillFull && !(end > current!.End))
        {
            _windows[key] = current with { Rejected = current.Rejected || rejected, Overage = current.Overage || limit.UsesOverage };
            return;
        }

        var overage = limit.UsesOverage || (full && stillFull && current!.Overage);
        _windows[key] = new Window(limit.Utilization, end, rejected, overage, limit.UsesOverage && !named);
    }

    public bool HasOverage(DateTimeOffset now) => _windows.Values.Any(window => window.Overage && window.IsActive(now));

    public double? Utilization(DateTimeOffset now, string? model) => Active(now, model).Max(window => window.Utilization);

    // A full account is usable again when its last full window ends
    public DateTimeOffset? FullUntil(DateTimeOffset now, string? model = null) =>
        Active(now, model).Where(window => window.Full).Select(window => window.End)
            .Concat(_guesses.Values.Where(until => until > now).Select(until => (DateTimeOffset?)until))
            .Max();

    // Other windows of the plan say nothing about an overage
    private void NameOverageEnd(string key, LimitReported limit, DateTimeOffset now)
    {
        foreach (var (name, window) in _windows.Where(entry => entry.Value.Untimed && entry.Value.IsActive(now)).ToList())
        {
            if (limit.UsesOverage || name == key)
            {
                _windows[name] = window with { End = limit.ResetsAt, Untimed = false };
            }
        }
    }

    // Overage costs money, so it counts for every model
    private IEnumerable<Window> Active(DateTimeOffset now, string? model) =>
        _windows.Where(entry => entry.Value.IsActive(now) && (entry.Value.Overage || ModelWindow.AppliesTo(entry.Key, model)))
            .Select(entry => entry.Value);

    private sealed record Window(double? Utilization, DateTimeOffset? End, bool Rejected, bool Overage, bool Untimed)
    {
        public bool Full => Rejected || Overage;

        public bool IsActive(DateTimeOffset now) => End is null || End > now;
    }
}
