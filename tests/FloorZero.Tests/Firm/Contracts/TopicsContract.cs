using FloorZero.Core.Firm;

namespace FloorZero.Tests.Firm.Contracts;

public abstract class TopicsContract : FirmContract
{
    [Fact]
    public async Task Topic_starts_with_the_words_of_the_ceo()
    {
        var topic = await TopicAsync(PlanGate.Required);

        var message = Assert.Single(await Stores.Messages.ListAsync(topic.Id, Ct));

        Assert.Equal((MessageSender.Ceo, CeoText, false), (message.Sender, message.Text, message.ForCeo));
        Assert.Equal(MessageTarget.Topic(topic.Id), message.Target);
        Assert.Null(message.DeliveredAt);
        Assert.Equal((PlanGate.Required, Device, false), (topic.Plan, topic.DeviceId, topic.Held));
        Assert.Null(topic.SessionId);
    }

    [Fact]
    public async Task Second_session_for_a_topic_is_refused()
    {
        var topic = await TopicAsync();
        var session = Guid.NewGuid();
        var next = Guid.NewGuid();

        Assert.True(await Stores.Topics.AttachSessionAsync(topic.Id, Device, null, session, Ct));
        Assert.False(await Stores.Topics.AttachSessionAsync(topic.Id, Device, null, next, Ct));
        Assert.False(await Stores.Topics.AttachSessionAsync(topic.Id, OtherDevice, session, next, Ct));
        Assert.Equal(session, (await FreshAsync(topic)).SessionId);
        Assert.True(await Stores.Topics.AttachSessionAsync(topic.Id, Device, session, next, Ct));
    }

    [Fact]
    public async Task Take_over_clears_the_session()
    {
        var topic = await TopicAsync();
        await Stores.Topics.AttachSessionAsync(topic.Id, Device, null, Guid.NewGuid(), Ct);
        await Stores.Topics.HoldAsync(topic.Id, "Budget erreicht.", Ct);

        Assert.True(await Stores.Topics.TakeOverAsync(topic.Id, Device, OtherDevice, Ct));

        var taken = await FreshAsync(topic);
        Assert.Equal((OtherDevice, (Guid?)null, true), (taken.DeviceId, taken.SessionId, taken.Held));
    }

    [Fact]
    public async Task Unknown_topic_is_answered_with_false()
    {
        var unknown = Guid.NewGuid();

        Assert.False(await Stores.Topics.HoldAsync(unknown, "Budget erreicht.", Ct));
        Assert.False(await Stores.Topics.AttachSessionAsync(unknown, Device, null, Guid.NewGuid(), Ct));
        Assert.False(await Stores.Topics.TakeOverAsync(unknown, Device, OtherDevice, Ct));
    }

    [Fact]
    public async Task Times_are_kept_to_the_microsecond()
    {
        var whole = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var topic = await TopicAsync();
        var order = await OrderAsync(topic);

        await Stores.Topics.DelayAsync(topic.Id, whole.AddTicks(1234567), Ct);
        var parked = await MoveAsync(order, new OrderChange(OrderState.Parked) { NotBefore = whole.AddTicks(1234567) });

        Assert.Equal(whole.AddTicks(1234560), (await FreshAsync(topic)).NotBefore);
        Assert.Equal(whole.AddTicks(1234560), parked.NotBefore);
        Assert.Equal(0, parked.ChangedAt.Ticks % TimeSpan.TicksPerMicrosecond);
    }

    [Fact]
    public async Task Take_over_from_a_wrong_device_fails()
    {
        var topic = await TopicAsync();
        var session = Guid.NewGuid();
        await Stores.Topics.AttachSessionAsync(topic.Id, Device, null, session, Ct);

        Assert.False(await Stores.Topics.TakeOverAsync(topic.Id, OtherDevice, Guid.NewGuid(), Ct));

        var kept = await FreshAsync(topic);
        Assert.Equal((Device, (Guid?)session), (kept.DeviceId, kept.SessionId));
    }

    [Fact]
    public async Task Hold_reports_once()
    {
        var topic = await TopicAsync();

        Assert.True(await Stores.Topics.HoldAsync(topic.Id, "Budget erreicht.", Ct));
        Assert.False(await Stores.Topics.HoldAsync(topic.Id, "Budget erreicht.", Ct));

        Assert.True((await FreshAsync(topic)).Held);
        var report = Assert.Single(await Stores.Messages.ListAsync(topic.Id, Ct), message => message.ForCeo);
        Assert.Equal((MessageSender.System, "Budget erreicht."), (report.Sender, report.Text));
    }

    [Fact]
    public async Task Word_of_the_ceo_releases_a_held_topic()
    {
        var topic = await TopicAsync();
        var until = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await Stores.Topics.HoldAsync(topic.Id, "Budget erreicht.", Ct);
        await Stores.Topics.DelayAsync(topic.Id, until, Ct);
        await SayAsync(MessageTarget.Topic(topic.Id), "Hinweis.", MessageSender.System);
        var held = await FreshAsync(topic);
        Assert.Equal((true, until), (held.Held, held.NotBefore));

        var order = await OrderAsync(topic);
        await SayAsync(MessageTarget.Order(order.Id));

        var released = await FreshAsync(topic);
        Assert.Equal((false, (DateTimeOffset?)null), (released.Held, released.NotBefore));
    }

    [Fact]
    public async Task Topics_are_found_and_listed_newest_first()
    {
        var first = await TopicAsync();
        var second = await TopicAsync();

        Assert.Equal(first.Id, (await Stores.Topics.FindAsync(first.Number, Ct))!.Id);
        Assert.Null(await Stores.Topics.FindAsync(Guid.NewGuid(), Ct));
        Assert.Equal(second.Id, Assert.Single(await Stores.Topics.ListAsync(1, Ct)).Id);
        Assert.Equal([second.Id, first.Id], (await Stores.Topics.ListAsync(20, Ct)).Select(topic => topic.Id));
    }
}
