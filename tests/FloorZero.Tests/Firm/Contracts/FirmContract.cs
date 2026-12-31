using FloorZero.Core.Firm;
using FloorZero.Core.Sessions;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Firm.Contracts;

public abstract class FirmContract
{
    protected const string CeoText = "Bau den Warenkorb für acme/shop.";

    protected abstract IFirmStores Stores { get; }

    protected abstract IFirmSeed Seed { get; }

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    protected Guid Device { get; } = Guid.NewGuid();

    protected Guid OtherDevice { get; } = Guid.NewGuid();

    // So that a later time differs from an earlier one
    protected static Task LaterAsync() => Task.Delay(TimeSpan.FromMilliseconds(2), Ct);

    protected Task<FirmSnapshot> SnapshotAsync() => Stores.State.ReadAsync(Device, Ct);

    protected async Task<Person> PersonAsync(string role) => (await SnapshotAsync()).People.Single(person => person.Role == role);

    protected async Task<Topic> TopicAsync(PlanGate plan = PlanGate.None) =>
        await Stores.Topics.CreateAsync(new NewTopic("Warenkorb", (await PersonAsync("cto")).Id, Device, CeoText, plan), Ct);

    protected async Task<Topic> FreshAsync(Topic topic) => (await Stores.Topics.FindAsync(topic.Id, Ct))!;

    protected async Task<NewOrder> NewOrderAsync(Topic topic, string role = "backend", string title = "Warenkorb",
        Guid? parent = null, Guid? device = null) =>
        new(topic.Id, parent, OrderKind.Work, OrderPlace.Worktree, null, null, device ?? Device,
            (await PersonAsync(role)).Id, topic.PersonId, title, CeoText, "Baue ihn.");

    protected async Task<Order> CreateAsync(NewOrder order) => (await Stores.Orders.CreateAsync(order, Ct))!;

    protected async Task<Order> OrderAsync(Topic topic, string role = "backend", string title = "Warenkorb", Guid? parent = null) =>
        await CreateAsync(await NewOrderAsync(topic, role, title, parent));

    protected async Task<Order> FreshAsync(Order order) => (await Stores.Orders.FindAsync(order.Id, Ct))!;

    protected Task<bool> ClaimAsync(Order order, Guid? session = null) =>
        Stores.Orders.ClaimAsync(order.Id, order.DeviceId, session ?? Guid.NewGuid(), Ct);

    protected async Task<Order> RunningAsync(Order order)
    {
        Assert.True(await ClaimAsync(order));
        return await FreshAsync(order);
    }

    protected async Task<Guid> SessionAsync(SessionOwner owner, SessionState state = SessionState.Running)
    {
        var id = Guid.NewGuid();
        await Seed.AddSessionAsync(id, Device, owner, state);
        return id;
    }

    // Claims the order and writes the row of its session
    protected async Task<Guid> OrderSessionAsync(Order order, SessionState state = SessionState.Running)
    {
        var id = await SessionAsync(new SessionOwner(order.PersonId, order.TopicId, order.Id), state);
        Assert.True(await ClaimAsync(order, id));
        return id;
    }

    protected async Task<Guid> TopicSessionAsync(Topic topic, SessionState state = SessionState.Running)
    {
        var id = await SessionAsync(new SessionOwner(topic.PersonId, topic.Id, null), state);
        var current = (await FreshAsync(topic)).SessionId;
        Assert.True(await Stores.Topics.AttachSessionAsync(topic.Id, Device, current, id, Ct));
        return id;
    }

    protected async Task<Order> MoveAsync(Order order, OrderChange change)
    {
        var current = await FreshAsync(order);
        Assert.True(await Stores.Orders.ApplyAsync(order.Id, null, current.State, change, Ct));
        return await FreshAsync(order);
    }

    protected Task<Order> MoveAsync(Order order, OrderState state) => MoveAsync(order, new OrderChange(state));

    protected Task<Message> SayAsync(MessageTarget target, string text = "Weiter.", MessageSender sender = MessageSender.Ceo) =>
        Stores.Messages.AddAsync(new NewMessage(target, sender, text), Ct);

    protected Task<IReadOnlyList<Message>> UndeliveredAsync(MessageTarget target) => Stores.Messages.UndeliveredAsync(target, Ct);

    protected Task<Question> AskAsync(Order order, bool blocking = true) =>
        Stores.Questions.AskAsync(
            new NewQuestion(order.TopicId, order.Id, order.PersonId, "Welche Farbe?", ["Blau", "Rot"], blocking), Ct);

    protected async Task<IReadOnlyList<Question>> OpenQuestionsAsync() => await Stores.Questions.ListOpenAsync(Ct);

    // The message the CEO wrote when the topic was created is read, so only what follows is mail
    protected async Task ReadFirstMessageAsync(Topic topic)
    {
        var session = Guid.NewGuid();
        Assert.True(await Stores.Topics.AttachSessionAsync(topic.Id, Device, topic.SessionId, session, Ct));
        var ids = (await UndeliveredAsync(MessageTarget.Topic(topic.Id))).Select(message => message.Id).ToList();
        await Stores.Messages.MarkDeliveredAsync(ids, session, Ct);
    }
}
