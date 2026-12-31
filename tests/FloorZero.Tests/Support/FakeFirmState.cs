using FloorZero.Core.Firm;
using FloorZero.Core.Sessions;

namespace FloorZero.Tests.Support;

internal sealed class FakeFirmState(FakeFirm firm, FakeAlarm alarm) : IFirmState
{
    private readonly Dictionary<Guid, (string Name, DateTimeOffset Seen)> _devices = [];

    public Task<FirmSnapshot> ReadAsync(Guid deviceId, CancellationToken ct) => firm.CallAsync((memory, now) =>
    {
        var orders = memory.Orders.Values.Where(order => !OrderFlow.IsFinished(order.State)
            || (order.Kind == OrderKind.Review && order.ParentId is { } parent
                && memory.Orders[parent].State == OrderState.InReview));
        var unread = memory.Messages.Where(message => message.DeliveredAt is null && !message.ForCeo).ToList();
        var fromCeo = unread.Where(message => message.Sender == MessageSender.Ceo).ToList();
        return new FirmSnapshot(now, alarm.Newest() is not null, memory.People, [.. memory.Topics.Values],
            [.. orders.OrderBy(order => order.Number)])
        {
            Mail = unread.GroupBy(message => message.Target.OrderId ?? message.Target.TopicId!.Value)
                .ToDictionary(mail => mail.Key, mail => mail.Max(message => message.CreatedAt)),
            WordAt = WordAt(memory),
            CeoMail = fromCeo.Select(message => message.Target.OrderId).OfType<Guid>().ToHashSet(),
            CalledHere = fromCeo.Where(message => memory.TypedOn.TryGetValue(message.Id, out var device) && device == deviceId)
                .Select(message => message.Target.TopicId).OfType<Guid>().ToHashSet(),
            AwaitingCeo = AwaitingCeo(memory),
            Decided = Decided(memory),
            Interrupted = Interrupted(memory),
            Spent = Spent(memory),
            DevicesSeen = _devices.ToDictionary(device => device.Key, device => device.Value.Seen),
            DeviceNames = _devices.ToDictionary(device => device.Key, device => device.Value.Name),
        };
    }, ct);

    public Task SeenAsync(Guid deviceId, string deviceName, CancellationToken ct) =>
        firm.CallAsync((_, now) => { _devices[deviceId] = (deviceName, now); }, ct);

    public Task<SessionPlace?> PlaceOfAsync(Guid sessionId, CancellationToken ct) => firm.CallAsync((memory, _) =>
    {
        if (!memory.Sessions.TryGetValue(sessionId, out var session) || !memory.IsCurrent(sessionId)) return null;

        var order = session.Owner.OrderId is { } id ? memory.Orders[id] : null;
        var topic = memory.Topics[order?.TopicId ?? session.Owner.TopicId!.Value];
        var personId = order?.PersonId ?? topic.PersonId;
        return new SessionPlace(memory.People.Single(person => person.Id == personId), topic, order);
    }, ct);

    private static Dictionary<Guid, DateTimeOffset> WordAt(FirmMemory memory) => memory.Messages
        .Where(message => message.Target.OrderId is { } id && (message.Sender == MessageSender.Ceo
            || (message.Sender == MessageSender.Person && message.PersonId == memory.Orders[id].DelegatedBy)))
        .GroupBy(message => message.Target.OrderId!.Value)
        .ToDictionary(word => word.Key, word => word.Max(message => message.CreatedAt));

    private static HashSet<Guid> AwaitingCeo(FirmMemory memory)
    {
        var asked = memory.OpenQuestions.Where(question => question.Blocking).Select(question => question.OrderId);
        // An ended session cannot use an approval any more, the CEO is not shown it
        var held = memory.Approvals.Where(approval => approval.Granted is null && memory.IsCurrent(approval.SessionId))
            .Select(approval => memory.Sessions[approval.SessionId])
            .Where(session => session.State != SessionState.Ended)
            .Select(session => session.Owner.OrderId);
        return asked.Concat(held).OfType<Guid>().ToHashSet();
    }

    private static HashSet<Guid> Decided(FirmMemory memory) => memory.Approvals
        .Where(approval => approval.Granted is not null && !approval.Told && memory.IsCurrent(approval.SessionId))
        .Select(approval => memory.Sessions[approval.SessionId].Owner)
        .Select(owner => owner.OrderId ?? owner.TopicId).OfType<Guid>().ToHashSet();

    private static HashSet<Guid> Interrupted(FirmMemory memory) => memory.Topics.Values
        .Where(topic => topic.SessionId is { } id && memory.Sessions.GetValueOrDefault(id)
            is { State: SessionState.Running or SessionState.Parked })
        .Select(topic => topic.Id).ToHashSet();

    private static Dictionary<Guid, decimal> Spent(FirmMemory memory) => memory.Costs
        .Select(cost => (Cost: cost, Topic: memory.TopicOf(memory.Sessions[cost.SessionId].Owner)))
        .Where(row => row.Topic is { } topic && row.Cost.At >= memory.BudgetFrom[topic])
        .GroupBy(row => row.Topic!.Value)
        .ToDictionary(topic => topic.Key, topic => topic.Sum(row => row.Cost.Usd));
}
