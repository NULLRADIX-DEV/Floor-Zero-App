using FloorZero.Core.Firm;

namespace FloorZero.Tests.Support;

internal sealed class FakeAlarm(FakeFirm firm) : IAlarm
{
    // Oldest first
    private readonly List<Guid> _raised = [];
    private readonly HashSet<Guid> _released = [];

    public Task RaiseAsync(Guid alarmId, Guid deviceId, CancellationToken ct) => firm.CallAsync((_, _) =>
    {
        if (!_raised.Contains(alarmId)) _raised.Add(alarmId);
    }, ct);

    public Task<AlarmState> FindAsync(Guid alarmId, CancellationToken ct) => firm.CallAsync(
        (_, _) => !_raised.Contains(alarmId) ? AlarmState.Unknown
            : _released.Contains(alarmId) ? AlarmState.Released
            : AlarmState.Open,
        ct);

    public Task<Guid?> FindOpenAsync(CancellationToken ct) => firm.CallAsync((_, _) => Newest(), ct);

    public Task ReleaseAsync(CancellationToken ct) => firm.CallAsync((_, _) => _released.UnionWith(_raised), ct);

    // Only inside a call
    internal Guid? Newest()
    {
        var index = _raised.FindLastIndex(id => !_released.Contains(id));
        return index < 0 ? null : _raised[index];
    }
}
