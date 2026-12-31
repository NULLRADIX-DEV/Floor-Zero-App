using FloorZero.Core.Firm;
using FloorZero.Core.Sessions;
using FloorZero.Core.Text;

namespace FloorZero.Tests.Support;

// The rows of the fake and the writes more than one store makes
internal sealed class FirmMemory
{
    private long _number;

    public IReadOnlyList<Person> People { get; } =
        [.. FirmTemplate.People.Select(person => new Person(Guid.NewGuid(), person.Role, person.Name, person.Model))];

    public Dictionary<Guid, Topic> Topics { get; } = [];

    public Dictionary<Guid, Order> Orders { get; } = [];

    public List<Message> Messages { get; } = [];

    // Where the CEO typed, by message
    public Dictionary<Guid, Guid> TypedOn { get; } = [];

    // Answered and closed ones are never read again
    public List<Question> OpenQuestions { get; } = [];

    public Dictionary<Guid, SessionRow> Sessions { get; } = [];

    public List<ApprovalRow> Approvals { get; } = [];

    public List<CostRow> Costs { get; } = [];

    // The last word of the CEO, by topic
    public Dictionary<Guid, DateTimeOffset> BudgetFrom { get; } = [];

    public long NextNumber() => ++_number;

    public void RequireSession(Guid id)
    {
        if (!Sessions.ContainsKey(id)) throw new FakeDbException("Unknown session.");
    }

    // DATETIME(6) keeps microseconds
    public static DateTimeOffset AsStored(DateTimeOffset time) => time.AddTicks(-(time.Ticks % TimeSpan.TicksPerMicrosecond));

    public Topic RequireTopic(Guid id) => Topics.GetValueOrDefault(id) ?? throw new FakeDbException("Unknown topic.");

    public Order RequireOrder(Guid id) => Orders.GetValueOrDefault(id) ?? throw new FakeDbException("Unknown order.");

    // Null for a session of neither an order nor a topic
    public Guid? TopicOf(SessionOwner owner) => owner.OrderId is { } order ? Orders[order].TopicId : owner.TopicId;

    // Still the one of its order or topic
    public bool IsCurrent(Guid sessionId)
    {
        var owner = Sessions[sessionId].Owner;
        if (owner.OrderId is { } order) return Orders[order].SessionId == sessionId;
        return owner.TopicId is { } topic && Topics[topic].SessionId == sessionId;
    }

    public void RequirePerson(Guid? id)
    {
        if (id is not null && People.All(person => person.Id != id)) throw new FakeDbException("Unknown person.");
    }

    // Everything a message points to, before anything is written
    public void Require(NewMessage message)
    {
        if (message.Target.OrderId is { } order) RequireOrder(order);
        else RequireTopic(message.Target.TopicId!.Value);
        RequirePerson(message.PersonId);
    }

    public Message Write(NewMessage message, DateTimeOffset now)
    {
        if (message.Id is { } id && Messages.FirstOrDefault(written => written.Id == id) is { } first) return first;

        Require(message);
        var target = message.Target;
        var text = message.Text;
        var topicId = target.TopicId ?? Orders[target.OrderId!.Value].TopicId;
        if (target.OrderId is { } orderId && OrderFlow.IsFinished(Orders[orderId].State))
        {
            target = MessageTarget.Topic(topicId);
            text = Redirected(Orders[orderId], text);
        }

        if (message.Sender == MessageSender.Ceo)
        {
            Topics[topicId] = Topics[topicId] with { Held = false, NotBefore = null };
            BudgetFrom[topicId] = now;
        }

        var row = new Message(message.Id ?? Guid.NewGuid(), NextNumber(), target, message.Sender, message.PersonId,
            EventText.Clean(text), message.ForCeo, now, DeliveredAt: null);
        Messages.Add(row);
        if (message.DeviceId is { } device) TypedOn[row.Id] = device;
        return row;
    }

    public Question Ask(NewQuestion question, DateTimeOffset now)
    {
        RequireTopic(question.TopicId);
        if (question.OrderId is { } order) RequireOrder(order);
        RequirePerson(question.PersonId);

        var row = new Question(Guid.NewGuid(), NextNumber(), question.TopicId, question.OrderId, question.PersonId,
            EventText.Clean(question.Text), [.. question.Options.Select(EventText.Clean)], question.Blocking, now);
        OpenQuestions.Add(row);
        return row;
    }

    // What a finished order leaves behind
    public void Close(Order order)
    {
        OpenQuestions.RemoveAll(question => question.OrderId == order.Id);
        for (var index = 0; index < Messages.Count; index++)
        {
            var message = Messages[index];
            if (message.Target.OrderId != order.Id || message.DeliveredAt is not null || message.ForCeo) continue;
            Messages[index] = message with
            {
                Target = MessageTarget.Topic(order.TopicId),
                Text = EventText.Clean(Redirected(order, message.Text)),
            };
        }
    }

    private static string Redirected(Order order, string text) => $"Zu Auftrag {order.Number} „{order.Title}“ (beendet):\n{text}";
}
