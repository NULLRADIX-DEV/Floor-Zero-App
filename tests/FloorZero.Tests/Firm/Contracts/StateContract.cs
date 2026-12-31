using FloorZero.Core.Firm;
using FloorZero.Core.Sessions;

namespace FloorZero.Tests.Firm.Contracts;

public abstract class StateContract : FirmContract
{
    [Fact]
    public async Task Snapshot_holds_reviews_of_an_order_in_review()
    {
        var topic = await TopicAsync();
        var order = await OrderAsync(topic);
        var review = await CreateAsync(await NewOrderAsync(topic, "tester", parent: order.Id) with { Kind = OrderKind.Review });
        await MoveAsync(review, OrderState.CheckedOff);
        await MoveAsync(await OrderAsync(topic, "devops", parent: order.Id), OrderState.Done);
        await MoveAsync(order, OrderState.InReview);

        Assert.Equal(new[] { order.Id, review.Id }.Order(), (await SnapshotAsync()).Orders.Select(open => open.Id).Order());

        await MoveAsync(order, OrderState.Waiting);
        Assert.Equal([order.Id], (await SnapshotAsync()).Orders.Select(open => open.Id));
    }

    [Fact]
    public async Task Snapshot_leaves_out_finished_orders()
    {
        var topic = await TopicAsync();
        var done = await OrderAsync(topic);
        var checkedOff = await OrderAsync(topic, "frontend");
        var cancelled = await OrderAsync(topic, "devops");
        var open = await OrderAsync(topic, "tester");
        await MoveAsync(done, OrderState.Done);
        await MoveAsync(checkedOff, OrderState.CheckedOff);
        await MoveAsync(cancelled, OrderState.Cancelled);

        var snapshot = await SnapshotAsync();

        Assert.Equal(open.Id, Assert.Single(snapshot.Orders).Id);
        Assert.Equal(topic.Id, Assert.Single(snapshot.Topics).Id);
        Assert.Equal(8, snapshot.People.Count);
    }

    [Fact]
    public async Task Finished_review_without_an_order_is_left_out()
    {
        var topic = await TopicAsync();
        var review = await CreateAsync(await NewOrderAsync(topic, "tester") with { Kind = OrderKind.Review });
        await MoveAsync(review, OrderState.CheckedOff);

        Assert.Empty((await SnapshotAsync()).Orders);
    }

    [Fact]
    public async Task People_come_in_the_order_of_the_template() =>
        Assert.Equal(FirmTemplate.People.Select(person => person.Role), (await SnapshotAsync()).People.Select(person => person.Role));

    [Fact]
    public async Task Mail_names_the_newest_message()
    {
        var topic = await TopicAsync();
        var order = await OrderAsync(topic);
        var quiet = await OrderAsync(topic, "frontend");
        await SayAsync(MessageTarget.Order(order.Id), "eins", MessageSender.System);
        var newest = await SayAsync(MessageTarget.Order(order.Id), "zwei", MessageSender.System);
        await Stores.Messages.AddAsync(
            new NewMessage(MessageTarget.Order(quiet.Id), MessageSender.Person, "Antwort.") { ForCeo = true }, Ct);

        var snapshot = await SnapshotAsync();

        Assert.Equal(newest.CreatedAt, snapshot.Mail[order.Id]);
        Assert.True(snapshot.Mail.ContainsKey(topic.Id));
        Assert.False(snapshot.Mail.ContainsKey(quiet.Id));
        Assert.Empty(snapshot.CeoMail);
        await SayAsync(MessageTarget.Order(order.Id));
        Assert.Equal([order.Id], (await SnapshotAsync()).CeoMail);
    }

    [Fact]
    public async Task Last_word_to_an_order_is_named()
    {
        var topic = await TopicAsync();
        var order = await OrderAsync(topic);
        var quiet = await OrderAsync(topic, "devops");
        var target = MessageTarget.Order(order.Id);
        var from = (Guid person) => Stores.Messages.AddAsync(
            new NewMessage(target, MessageSender.Person, "Weiter.") { PersonId = person }, Ct);
        var word = async () => (await SnapshotAsync()).WordAt[order.Id];

        var ofCeo = await SayAsync(target);
        Assert.Equal(ofCeo.CreatedAt, await word());

        await LaterAsync();
        var ofDelegator = await from(order.DelegatedBy);
        Assert.Equal(ofDelegator.CreatedAt, await word());

        await LaterAsync();
        await SayAsync(target, sender: MessageSender.System);
        await from((await PersonAsync("frontend")).Id);
        Assert.Equal(ofDelegator.CreatedAt, await word());

        var ids = (await UndeliveredAsync(target)).Select(message => message.Id).ToList();
        await Stores.Messages.MarkDeliveredAsync(ids, await OrderSessionAsync(order), Ct);
        Assert.Empty(await UndeliveredAsync(target));
        Assert.Equal(ofDelegator.CreatedAt, await word());
        Assert.DoesNotContain(quiet.Id, (await SnapshotAsync()).WordAt.Keys);
    }

    [Fact]
    public async Task Open_approval_awaits_the_ceo()
    {
        var topic = await TopicAsync();
        var waits = await OrderAsync(topic);
        var decided = await OrderAsync(topic, "frontend");
        var ended = await OrderAsync(topic, "devops");
        var replaced = await OrderAsync(topic, "tester");

        // The usual case: the session is parked while its order waits
        await Seed.AddApprovalAsync(await OrderSessionAsync(waits, SessionState.Parked), null);
        await Seed.AddApprovalAsync(await OrderSessionAsync(decided), true);
        await Seed.AddApprovalAsync(await OrderSessionAsync(ended, SessionState.Ended), null);
        await Seed.AddApprovalAsync(await SessionAsync(new SessionOwner(replaced.PersonId, topic.Id, replaced.Id)), null);
        await OrderSessionAsync(replaced);

        Assert.Equal([waits.Id], (await SnapshotAsync()).AwaitingCeo);
    }

    [Fact]
    public async Task Read_decision_is_not_decided_any_more()
    {
        var topic = await TopicAsync();
        var order = await OrderAsync(topic);
        var open = await OrderAsync(topic, "frontend");
        var replaced = await OrderAsync(topic, "devops");
        var ofOrder = await OrderSessionAsync(order, SessionState.Parked);
        var ofTopic = await TopicSessionAsync(topic, SessionState.Sleeping);
        await Seed.AddApprovalAsync(ofOrder, true);
        await Seed.AddApprovalAsync(ofTopic, false);
        await Seed.AddApprovalAsync(await OrderSessionAsync(open), null);
        await Seed.AddApprovalAsync(await SessionAsync(new SessionOwner(replaced.PersonId, topic.Id, replaced.Id)), true);
        await OrderSessionAsync(replaced);
        Assert.Equal(new[] { order.Id, topic.Id }.Order(), (await SnapshotAsync()).Decided.Order());

        // The session of an order names the topic too, only the order is to be woken
        await Seed.TellAsync(ofTopic);
        Assert.Equal([order.Id], (await SnapshotAsync()).Decided);

        await Seed.TellAsync(ofOrder);
        Assert.Empty((await SnapshotAsync()).Decided);
    }

    [Fact]
    public async Task Topic_with_a_running_session_is_interrupted()
    {
        var running = await TopicAsync();
        var parked = await TopicAsync();
        var sleeping = await TopicAsync();
        var ended = await TopicAsync();
        await TopicSessionAsync(running);
        await TopicSessionAsync(parked, SessionState.Parked);
        await TopicSessionAsync(sleeping);
        await TopicSessionAsync(sleeping, SessionState.Sleeping);
        await TopicSessionAsync(ended, SessionState.Ended);
        await OrderSessionAsync(await OrderAsync(ended));

        Assert.Equal(new[] { running.Id, parked.Id }.Order(), (await SnapshotAsync()).Interrupted.Order());
    }

    [Fact]
    public async Task Spending_starts_anew_after_a_word_of_the_ceo()
    {
        var topic = await TopicAsync();
        var quiet = await TopicAsync();
        var order = await OrderAsync(topic);
        var replaced = await TopicSessionAsync(topic);
        await Seed.AddCostAsync(replaced, 1.5m);
        await Seed.AddCostAsync(await TopicSessionAsync(topic), 0.25m);
        await Seed.AddCostAsync(await OrderSessionAsync(order), 2.25m);
        await SayAsync(MessageTarget.Topic(topic.Id), "Hinweis.", MessageSender.System);

        var spent = (await SnapshotAsync()).Spent;
        Assert.Equal((4m, 0m), (spent.GetValueOrDefault(topic.Id), spent.GetValueOrDefault(quiet.Id)));

        await LaterAsync();
        await SayAsync(MessageTarget.Order(order.Id));
        Assert.Equal(0m, (await SnapshotAsync()).Spent.GetValueOrDefault(topic.Id));

        await LaterAsync();
        await Seed.AddCostAsync(replaced, 0.5m);
        Assert.Equal(0.5m, (await SnapshotAsync()).Spent[topic.Id]);
    }

    [Fact]
    public async Task Replaced_session_has_no_place()
    {
        var topic = await TopicAsync();
        var order = await OrderAsync(topic);
        var ofTopic = await TopicSessionAsync(topic);
        var ofOrder = await OrderSessionAsync(order);
        var place = (await Stores.State.PlaceOfAsync(ofOrder, Ct))!;
        Assert.Equal((order.PersonId, topic.Id, order.Id), (place.Person.Id, place.Topic.Id, place.Order!.Id));
        place = (await Stores.State.PlaceOfAsync(ofTopic, Ct))!;
        Assert.Equal((topic.PersonId, topic.Id, null), (place.Person.Id, place.Topic.Id, place.Order));
        Assert.Null(await Stores.State.PlaceOfAsync(Guid.NewGuid(), Ct));

        await MoveAsync(order, OrderState.Waiting);
        await OrderSessionAsync(order);
        await TopicSessionAsync(topic);

        Assert.Null(await Stores.State.PlaceOfAsync(ofOrder, Ct));
        Assert.Null(await Stores.State.PlaceOfAsync(ofTopic, Ct));
    }

    [Fact]
    public async Task Message_typed_here_calls_here()
    {
        var here = await TopicAsync();
        var there = await TopicAsync();
        Assert.Equal(new[] { here.Id, there.Id }.Order(), (await SnapshotAsync()).CalledHere.Order());
        await ReadFirstMessageAsync(here);
        await ReadFirstMessageAsync(there);
        await Stores.Messages.AddAsync(
            new NewMessage(MessageTarget.Topic(here.Id), MessageSender.Ceo, "hier") { DeviceId = Device }, Ct);
        await Stores.Messages.AddAsync(
            new NewMessage(MessageTarget.Topic(there.Id), MessageSender.Ceo, "dort") { DeviceId = OtherDevice }, Ct);
        await Stores.Messages.AddAsync(
            new NewMessage(MessageTarget.Topic(there.Id), MessageSender.Person, "von hier") { DeviceId = Device }, Ct);

        Assert.Equal([here.Id], (await SnapshotAsync()).CalledHere);
    }

    [Fact]
    public async Task Snapshot_names_the_devices()
    {
        await Stores.State.SeenAsync(Device, "PC", Ct);
        await Stores.State.SeenAsync(OtherDevice, "Laptop", Ct);
        var before = (await SnapshotAsync()).DevicesSeen[Device];
        await LaterAsync();
        await Stores.State.SeenAsync(Device, "Büro-PC", Ct);

        var snapshot = await SnapshotAsync();
        Assert.True(snapshot.DevicesSeen[Device] > before);

        Assert.Equal(("Büro-PC", "Laptop"), (snapshot.DeviceNames[Device], snapshot.DeviceNames[OtherDevice]));
        Assert.Equal(2, snapshot.DevicesSeen.Count);
    }
}
