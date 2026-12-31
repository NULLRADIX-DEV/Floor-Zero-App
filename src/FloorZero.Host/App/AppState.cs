using FloorZero.Host.App.Contracts;

namespace FloorZero.Host.App;

public sealed class AppState(TimeProvider time)
{
    private const string NotReady = "Floor Zero ist noch nicht bereit. Bitte gleich noch einmal versuchen.";

    private readonly Lock _lock = new();
    private volatile Snapshot _now = new(new HostView("host", HostPhase.Starting, "", time.GetUtcNow(), "", Motion: true, NeedsApply: false), null);

    public event Action? Changed;

    public HostView Host => _now.View;

    public bool IsOpened => _now.Usable is not null;

    // A lost database stays opened, a read has to find out when it is back
    public OpenedHost Opened =>
        _now.Usable ?? throw new HostException(Host.Message is { Length: > 0 } message ? message : NotReady);

    // Without a newly opened host the last one stays
    public void Set(HostPhase phase, string message = "", OpenedHost? opened = null, HostPhase[]? onlyFrom = null)
    {
        lock (_lock)
        {
            var old = _now;
            if (onlyFrom is not null && !onlyFrom.Contains(old.View.Phase)) return;
            var next = new Snapshot(
                old.View with
                {
                    Phase = phase,
                    Message = message,
                    Since = phase == old.View.Phase ? old.View.Since : time.GetUtcNow(),
                    Device = opened?.Settings.DeviceName ?? old.View.Device,
                },
                opened ?? old.Opened);
            if (next == old) return;
            _now = next;
        }

        Changed?.Invoke();
    }

    private sealed record Snapshot(HostView View, OpenedHost? Opened)
    {
        public OpenedHost? Usable => View.Phase is HostPhase.Ready or HostPhase.NoDatabase ? Opened : null;
    }
}
