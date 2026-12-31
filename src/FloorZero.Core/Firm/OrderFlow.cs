namespace FloorZero.Core.Firm;

public static class OrderFlow
{
    private const int RoundsPerStop = 3;

    public static bool Allows(OrderState from, OrderState to) => from switch
    {
        OrderState.Done => to is OrderState.CheckedOff,
        _ when IsFinished(from) => false,
        _ when to is OrderState.Cancelled => true,
        OrderState.Waiting => to is OrderState.Running,
        OrderState.Running => true,
        OrderState.NeedsCeo or OrderState.Parked => to is OrderState.Waiting,
        OrderState.InReview => to is OrderState.Waiting or OrderState.Parked or OrderState.NeedsCeo or OrderState.Done,
        _ => false,
    };

    public static bool IsFinished(OrderState state) => state is OrderState.Done or OrderState.CheckedOff or OrderState.Cancelled;

    // Whether a manager still has something to wait for, stuck work would keep him for ever
    public static bool HasOpenOrders(Order order, IReadOnlyList<Order> orders, IReadOnlyDictionary<Guid, DateTimeOffset> mail) =>
        orders.Any(below => below.ParentId == order.Id && below.Kind != OrderKind.Review && !IsFinished(below.State)
            && !IsStalled(below, mail)
            && !orders.Any(review => review.Kind == OrderKind.Review && IsReviewing(review, below) && IsStalled(review, mail)));

    internal static bool IsReviewing(Order review, Order reviewed) =>
        review.ParentId == reviewed.Id && reviewed.State == OrderState.InReview && review.Commit == reviewed.Commit;

    // Newer than the park: a run that failed before reading must not start again
    internal static bool HasNewerMail(Order order, IReadOnlyDictionary<Guid, DateTimeOffset> mail) =>
        mail.TryGetValue(order.Id, out var sent) && sent > order.ChangedAt;

    internal static string WriteTo(string name, Order order) => $"Schreib {name} mit message und order {order.Number}, wie es weitergeht.";

    private static bool IsStalled(Order order, IReadOnlyDictionary<Guid, DateTimeOffset> mail) =>
        order is { State: OrderState.Parked, ParkReason: ParkReason.Stuck } && !HasNewerMail(order, mail);

    // parent: the reviewed order, only a review needs it
    public static MessageTarget Delegator(Order order, Order? parent)
    {
        var givenOut = order.Kind == OrderKind.Review ? parent : order;
        return givenOut?.ParentId is { } id ? MessageTarget.Order(id) : MessageTarget.Topic(order.TopicId);
    }

    public static OrderChange SentBack(Order order, string name, string finding)
    {
        var rounds = order.Rounds + 1;
        var toOrder = new NewMessage(MessageTarget.Order(order.Id), MessageSender.System, finding);
        if (rounds % RoundsPerStop != 0)
        {
            return new OrderChange(OrderState.Waiting) { Rounds = rounds, Messages = [toOrder] };
        }

        var toDelegator = new NewMessage(Delegator(order, null), MessageSender.System,
            $"Auftrag {order.Number} „{order.Title}“ steckt nach {rounds} Runden fest.\n\n" +
            $"{finding}\n\n{WriteTo(name, order)}");
        return new OrderChange(OrderState.Parked)
        {
            ParkReason = ParkReason.Stuck,
            Rounds = rounds,
            Messages = [toOrder, toDelegator],
        };
    }
}
