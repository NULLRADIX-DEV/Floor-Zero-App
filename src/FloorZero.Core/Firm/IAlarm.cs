namespace FloorZero.Core.Firm;

public enum AlarmState { Unknown, Open, Released }

public interface IAlarm
{
    // Does nothing when the id is known
    Task RaiseAsync(Guid alarmId, Guid deviceId, CancellationToken ct);

    Task<AlarmState> FindAsync(Guid alarmId, CancellationToken ct);

    // The newest one when several are open
    Task<Guid?> FindOpenAsync(CancellationToken ct);

    // Releases every open one
    Task ReleaseAsync(CancellationToken ct);
}
