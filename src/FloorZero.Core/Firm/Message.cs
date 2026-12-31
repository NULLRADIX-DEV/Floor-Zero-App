namespace FloorZero.Core.Firm;

public enum MessageSender { Ceo, Person, System }

public sealed record MessageTarget
{
    private MessageTarget(Guid? topicId, Guid? orderId)
    {
        TopicId = topicId;
        OrderId = orderId;
    }

    public Guid? TopicId { get; }

    public Guid? OrderId { get; }

    public static MessageTarget Topic(Guid id) => new(id, null);

    public static MessageTarget Order(Guid id) => new(null, id);
}

// On every way: goes to the topic when its order is finished
public sealed record NewMessage(MessageTarget Target, MessageSender Sender, string Text)
{
    // Set by a sender that may send twice, the second time gives the first row
    public Guid? Id { get; init; }

    public Guid? PersonId { get; init; }

    // Where the CEO typed it
    public Guid? DeviceId { get; init; }

    public bool ForCeo { get; init; }
}

public sealed record Message(Guid Id, long Number, MessageTarget Target, MessageSender Sender, Guid? PersonId, string Text, bool ForCeo,
    DateTimeOffset CreatedAt, DateTimeOffset? DeliveredAt);
