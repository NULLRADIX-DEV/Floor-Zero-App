namespace FloorZero.Core.Firm;

public interface IFirmState
{
    Task<FirmSnapshot> ReadAsync(Guid deviceId, CancellationToken ct);

    Task SeenAsync(Guid deviceId, string deviceName, CancellationToken ct);

    // Null when the session is no longer the one of its order or topic
    Task<SessionPlace?> PlaceOfAsync(Guid sessionId, CancellationToken ct);
}
