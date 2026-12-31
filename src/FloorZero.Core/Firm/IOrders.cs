namespace FloorZero.Core.Firm;

public interface IOrders
{
    // Gives an equal open order (topic, parent, person, title, check, commit) again. Null below a finished one
    Task<Order?> CreateAsync(NewOrder order, CancellationToken ct);

    Task<Order?> FindAsync(Guid id, CancellationToken ct);

    Task<Order?> FindAsync(long number, CancellationToken ct);

    Task<IReadOnlyList<Order>> ListAsync(Guid topicId, CancellationToken ct);

    // Done, not checked off yet
    Task<IReadOnlyList<Order>> ListUncheckedAsync(CancellationToken ct);

    Task<IReadOnlyList<Order>> ReviewsAsync(Guid orderId, CancellationToken ct);

    // Everybody who had a session on the order
    Task<IReadOnlySet<Guid>> InvolvedAsync(Guid orderId, CancellationToken ct);

    // Waiting to running. False when lost, on another device, or while the person or the folder is busy
    Task<bool> ClaimAsync(Guid orderId, Guid deviceId, Guid sessionId, CancellationToken ct);

    // All or nothing, at one moment. A finished order closes its questions and hands unread messages to the topic
    Task<bool> ApplyAsync(Guid orderId, Guid? sessionId, OrderState expected, OrderChange change, CancellationToken ct);

    // With everything below it. False when finished already
    Task<bool> CancelAsync(Guid orderId, CancellationToken ct);
}
