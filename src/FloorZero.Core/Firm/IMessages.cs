namespace FloorZero.Core.Firm;

public interface IMessages
{
    // A word of the CEO renews the budget and releases the topic
    Task<Message> AddAsync(NewMessage message, CancellationToken ct);

    // Oldest first, without those for the CEO
    Task<IReadOnlyList<Message>> UndeliveredAsync(MessageTarget target, CancellationToken ct);

    // Does nothing for a session that was replaced
    Task MarkDeliveredAsync(IReadOnlyList<Guid> messageIds, Guid sessionId, CancellationToken ct);

    // Oldest first, delivered ones too, with those to its orders
    Task<IReadOnlyList<Message>> ListAsync(Guid topicId, CancellationToken ct);
}
