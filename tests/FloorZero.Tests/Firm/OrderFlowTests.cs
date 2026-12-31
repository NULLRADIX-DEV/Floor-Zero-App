using FloorZero.Core.Firm;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Firm;

public sealed class OrderFlowTests
{
    private static readonly OrderState[] Finished = [OrderState.Done, OrderState.CheckedOff, OrderState.Cancelled];

    [Theory]
    [InlineData(OrderState.Waiting, OrderState.Running)]
    [InlineData(OrderState.Running, OrderState.Running)]
    [InlineData(OrderState.Running, OrderState.Waiting)]
    [InlineData(OrderState.Running, OrderState.NeedsCeo)]
    [InlineData(OrderState.Running, OrderState.InReview)]
    [InlineData(OrderState.Running, OrderState.Parked)]
    [InlineData(OrderState.Running, OrderState.Done)]
    [InlineData(OrderState.Running, OrderState.CheckedOff)]
    [InlineData(OrderState.NeedsCeo, OrderState.Waiting)]
    [InlineData(OrderState.Parked, OrderState.Waiting)]
    [InlineData(OrderState.InReview, OrderState.Waiting)]
    [InlineData(OrderState.InReview, OrderState.Parked)]
    [InlineData(OrderState.InReview, OrderState.NeedsCeo)]
    [InlineData(OrderState.InReview, OrderState.Done)]
    [InlineData(OrderState.Done, OrderState.CheckedOff)]
    public void Way_of_an_order_is_allowed(OrderState from, OrderState to) => Assert.True(OrderFlow.Allows(from, to));

    [Theory]
    [InlineData(OrderState.Waiting, OrderState.Waiting)]
    [InlineData(OrderState.Waiting, OrderState.Done)]
    [InlineData(OrderState.Waiting, OrderState.InReview)]
    [InlineData(OrderState.NeedsCeo, OrderState.Running)]
    [InlineData(OrderState.Parked, OrderState.Running)]
    [InlineData(OrderState.Parked, OrderState.Parked)]
    [InlineData(OrderState.InReview, OrderState.Running)]
    [InlineData(OrderState.InReview, OrderState.CheckedOff)]
    public void Shortcut_is_refused(OrderState from, OrderState to) => Assert.False(OrderFlow.Allows(from, to));

    [Fact]
    public void Finished_states_never_go_back()
    {
        foreach (var from in Finished)
        {
            foreach (var to in Enum.GetValues<OrderState>())
            {
                Assert.Equal(from == OrderState.Done && to == OrderState.CheckedOff, OrderFlow.Allows(from, to));
            }
        }
    }

    [Fact]
    public void Everything_open_can_be_cancelled() =>
        Assert.All(Enum.GetValues<OrderState>().Except(Finished),
            state => Assert.True(OrderFlow.Allows(state, OrderState.Cancelled)));

    [Fact]
    public void Done_checked_off_and_cancelled_are_finished() =>
        Assert.All(Enum.GetValues<OrderState>(),
            state => Assert.Equal(Finished.Contains(state), OrderFlow.IsFinished(state)));

    [Fact]
    public void Delegator_is_the_parent_order_or_the_topic()
    {
        var order = FirmSamples.Order(FirmSamples.Topic());
        var parent = Guid.NewGuid();

        Assert.Equal(MessageTarget.Topic(order.TopicId), OrderFlow.Delegator(order, null));
        Assert.Equal(MessageTarget.Order(parent), OrderFlow.Delegator(order with { ParentId = parent }, null));
    }

    [Fact]
    public void Blocked_review_tells_the_delegator_of_the_reviewed_order()
    {
        var topic = FirmSamples.Topic();
        var lead = Guid.NewGuid();
        var managed = FirmSamples.Order(topic) with { ParentId = lead };
        var direct = FirmSamples.Order(topic);

        Assert.Equal(MessageTarget.Order(lead),
            OrderFlow.Delegator(FirmSamples.Review(managed, ReviewCheck.Runs), managed));
        Assert.Equal(MessageTarget.Topic(topic.Id),
            OrderFlow.Delegator(FirmSamples.Review(direct, ReviewCheck.Runs), direct));
        Assert.Equal(MessageTarget.Topic(topic.Id), OrderFlow.Delegator(FirmSamples.Review(direct, ReviewCheck.Runs), null));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(3, 4)]
    public void Sent_back_waits_with_the_finding(int rounds, int expected)
    {
        var order = FirmSamples.Order(FirmSamples.Topic(), OrderState.InReview) with { Rounds = rounds };

        var change = OrderFlow.SentBack(order, "Kai Nowak", "Der Test fehlt.");

        Assert.Equal(OrderState.Waiting, change.State);
        Assert.Equal(expected, change.Rounds);
        Assert.Null(change.ParkReason);
        var message = Assert.Single(change.Messages);
        Assert.Equal(new NewMessage(MessageTarget.Order(order.Id), MessageSender.System, "Der Test fehlt."), message);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void Third_round_stops(int rounds)
    {
        var order = FirmSamples.Order(FirmSamples.Topic(), OrderState.InReview) with { Rounds = rounds };

        var change = OrderFlow.SentBack(order, "Kai Nowak", "Der Test fehlt.");

        Assert.Equal((OrderState.Parked, ParkReason.Stuck, rounds + 1), (change.State, change.ParkReason, change.Rounds));
        Assert.Equal([MessageTarget.Order(order.Id), OrderFlow.Delegator(order, null)], change.Messages.Select(m => m.Target));
        Assert.All(change.Messages, m => Assert.Equal(MessageSender.System, m.Sender));
        Assert.All(change.Messages, m => Assert.Contains("Der Test fehlt.", m.Text));
        Assert.Contains("7", change.Messages[1].Text);
        Assert.EndsWith("Schreib Kai Nowak mit message und order 7, wie es weitergeht.", change.Messages[1].Text);
    }

    private static readonly Order Manager = FirmSamples.Order(FirmSamples.Topic(), OrderState.Parked);

    private static readonly Order Part = FirmSamples.Order(FirmSamples.Topic()) with { ParentId = Manager.Id };

    private static Order Stuck(Order order) => order with { State = OrderState.Parked, ParkReason = ParkReason.Stuck };

    private static bool HasOpen(params Order[] below) => OrderFlow.HasOpenOrders(Manager, below, new Dictionary<Guid, DateTimeOffset>());

    [Fact]
    public void Open_order_below_counts_but_no_review_and_no_finished_one()
    {
        Assert.True(HasOpen(Part));
        Assert.True(HasOpen(Part with { State = OrderState.Parked, ParkReason = ParkReason.Accounts }));
        Assert.True(HasOpen(Part with { State = OrderState.NeedsCeo }));
        Assert.False(HasOpen(Part with { Kind = OrderKind.Review }));
        Assert.False(HasOpen(Part with { State = OrderState.Done }));
        Assert.False(HasOpen(Part with { ParentId = Guid.NewGuid() }));
    }

    [Fact]
    public void Stuck_order_moves_again_only_with_newer_mail()
    {
        var stuck = Stuck(Part);
        bool With(DateTimeOffset sent) =>
            OrderFlow.HasOpenOrders(Manager, [stuck], new Dictionary<Guid, DateTimeOffset> { [stuck.Id] = sent });

        Assert.False(HasOpen(stuck));
        Assert.False(With(stuck.ChangedAt));
        Assert.True(With(stuck.ChangedAt.AddSeconds(1)));
    }

    [Fact]
    public void Order_with_a_stuck_review_does_not_move()
    {
        var part = Part with { State = OrderState.InReview, Commit = FirmSamples.Commit };
        var review = Stuck(FirmSamples.Review(part, ReviewCheck.Runs));
        var mail = new Dictionary<Guid, DateTimeOffset> { [review.Id] = review.ChangedAt.AddSeconds(1) };

        Assert.True(HasOpen(part, FirmSamples.Review(part, ReviewCheck.Runs)));
        Assert.False(HasOpen(part, review));
        Assert.True(OrderFlow.HasOpenOrders(Manager, [part, review], mail));
        // Cancelled in the same second, so it holds nothing up
        Assert.True(HasOpen(part with { State = OrderState.Waiting }, review));
        Assert.True(HasOpen(part with { Commit = new string('2', 40) }, review));
    }
}
