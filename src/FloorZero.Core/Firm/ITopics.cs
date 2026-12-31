namespace FloorZero.Core.Firm;

public interface ITopics
{
    Task<Topic> CreateAsync(NewTopic topic, CancellationToken ct);

    Task<Topic?> FindAsync(Guid id, CancellationToken ct);

    Task<Topic?> FindAsync(long number, CancellationToken ct);

    Task<IReadOnlyList<Topic>> ListAsync(int newest, CancellationToken ct);

    // False when the topic has another session than expected or is on another device
    Task<bool> AttachSessionAsync(Guid topicId, Guid deviceId, Guid? expected, Guid sessionId, CancellationToken ct);

    // Clears the session
    Task<bool> TakeOverAsync(Guid topicId, Guid fromDevice, Guid toDevice, CancellationToken ct);

    // True only the first time, writes the message for the CEO with it
    Task<bool> HoldAsync(Guid topicId, string textForCeo, CancellationToken ct);

    Task DelayAsync(Guid topicId, DateTimeOffset until, CancellationToken ct);
}
