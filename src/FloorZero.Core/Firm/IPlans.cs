namespace FloorZero.Core.Firm;

public interface IPlans
{
    Task RequireAsync(Guid topicId, CancellationToken ct);

    // Closes the gate, also after an approval
    Task<Plan> SaveAsync(Guid topicId, string title, string markdown, CancellationToken ct);

    // Also writes the message of the CEO. False when decided already or not the newest version
    Task<bool> DecideAsync(Guid topicId, int version, bool approved, string? words, Guid deviceId, CancellationToken ct);

    Task<Plan?> FindLatestAsync(Guid topicId, CancellationToken ct);
}
