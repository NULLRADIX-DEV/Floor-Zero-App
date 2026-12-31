using FloorZero.Core.Firm;

namespace FloorZero.Tests.Firm;

public sealed class MessageTargetTests
{
    private static readonly Guid Id = Guid.NewGuid();

    [Fact]
    public void Message_target_is_topic_or_order()
    {
        var topic = MessageTarget.Topic(Id);
        var order = MessageTarget.Order(Id);

        Assert.Equal((Id, null), (topic.TopicId, topic.OrderId));
        Assert.Equal((null, Id), (order.TopicId, order.OrderId));
        Assert.NotEqual(topic, order);
        Assert.Empty(typeof(MessageTarget).GetConstructors());
    }
}
