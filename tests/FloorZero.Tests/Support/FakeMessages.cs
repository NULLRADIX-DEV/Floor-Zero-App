using FloorZero.Core.Firm;

namespace FloorZero.Tests.Support;

internal sealed class FakeMessages(FakeFirm firm) : IMessages
{
    public Task<Message> AddAsync(NewMessage message, CancellationToken ct) =>
        firm.CallAsync((memory, now) => memory.Write(message, now), ct);

    public Task<IReadOnlyList<Message>> UndeliveredAsync(MessageTarget target, CancellationToken ct) =>
        SelectAsync((_, message) => message.Target == target && message.DeliveredAt is null && !message.ForCeo, ct);

    public Task MarkDeliveredAsync(IReadOnlyList<Guid> messageIds, Guid sessionId, CancellationToken ct) =>
        firm.CallAsync((memory, now) =>
        {
            for (var index = 0; index < memory.Messages.Count; index++)
            {
                var message = memory.Messages[index];
                if (!messageIds.Contains(message.Id) || message.DeliveredAt is not null) continue;
                var current = message.Target.OrderId is { } order
                    ? memory.Orders[order].SessionId
                    : memory.Topics[message.Target.TopicId!.Value].SessionId;
                if (current == sessionId) memory.Messages[index] = message with { DeliveredAt = now };
            }
        }, ct);

    public Task<IReadOnlyList<Message>> ListAsync(Guid topicId, CancellationToken ct) =>
        SelectAsync((memory, message) =>
            (message.Target.TopicId ?? memory.Orders[message.Target.OrderId!.Value].TopicId) == topicId, ct);

    private Task<IReadOnlyList<Message>> SelectAsync(Func<FirmMemory, Message, bool> wanted, CancellationToken ct) =>
        firm.CallAsync<IReadOnlyList<Message>>(
            (memory, _) => [.. memory.Messages.Where(message => wanted(memory, message)).OrderBy(message => message.Number)], ct);
}
