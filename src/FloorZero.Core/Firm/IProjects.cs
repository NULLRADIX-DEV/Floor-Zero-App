namespace FloorZero.Core.Firm;

public interface IProjects
{
    // All places of this device, those not named are dropped
    Task ReplaceAsync(Guid deviceId, IReadOnlyList<ProjectPlace> places, CancellationToken ct);

    Task<Project?> FindAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<Project>> FindAsync(string nameOrRemote, CancellationToken ct);

    Task<IReadOnlyList<Project>> ListAsync(CancellationToken ct);
}
