using FloorZero.Core.Sessions;

namespace FloorZero.Core.Firm;

// Name: the person of the order. Parent: the reviewed order of a review
public sealed record TurnFacts(SessionEnding Ending, DateTimeOffset? RetryAt, string Text, ParkReason? StoppedFor, bool AwaitsCeo,
    bool HasOpenOrders, Order? Parent, string Name);

public static class TurnOutcome
{
    private const int MaxReminders = 2;
    private static readonly TimeSpan SoonestRetry = TimeSpan.FromMinutes(1);

    // Null: nothing to write
    public static OrderChange? Decide(Order order, TurnFacts facts, DateTimeOffset now)
    {
        if (order.State != OrderState.Running)
        {
            return null;
        }

        if (facts.StoppedFor is { } reason)
        {
            return Parked(reason);
        }

        return facts.Ending switch
        {
            SessionEnding.Finished or SessionEnding.AwaitingCeo when facts.AwaitsCeo => new(OrderState.NeedsCeo),
            // Decided while the turn ended
            SessionEnding.AwaitingCeo => new(OrderState.Waiting),
            SessionEnding.Finished => Unreported(order, facts),
            SessionEnding.Waiting => Parked(ParkReason.Accounts) with
            {
                NotBefore = facts.RetryAt > now ? facts.RetryAt : now + SoonestRetry,
            },
            SessionEnding.Interrupted => Parked(ParkReason.Stopped),
            SessionEnding.Failed or SessionEnding.Broken => Stuck(order, facts, "ist gescheitert", "Grund:"),
            SessionEnding.Held => new(OrderState.NeedsCeo)
            {
                Question = $"Die Sitzung zu Auftrag {order.Number} „{order.Title}“ wurde angehalten: {facts.Text}\n\n" +
                    "Soll es mit einer neuen Sitzung weitergehen?",
            },
            _ => throw new ArgumentOutOfRangeException(nameof(facts), facts.Ending, null),
        };
    }

    private static OrderChange Parked(ParkReason reason) => new(OrderState.Parked) { ParkReason = reason };

    private static OrderChange Unreported(Order order, TurnFacts facts)
    {
        if (facts.HasOpenOrders)
        {
            return Parked(ParkReason.Orders);
        }

        if (order.Reminders >= MaxReminders)
        {
            return Stuck(order, facts, "hat mehrmals ohne report beendet", $"{facts.Name} schrieb zuletzt:");
        }

        var reminder = new NewMessage(MessageTarget.Order(order.Id), MessageSender.System,
            "Du hast deine Runde beendet, ohne report zu rufen. Arbeite weiter und melde done oder blocked, " +
            "in einer Prüfung passed, changes oder blocked.");
        return new(OrderState.Waiting) { Reminders = order.Reminders + 1, Messages = [reminder] };
    }

    // Quoted: a text of an agent must not read like a word of Floor Zero
    private static OrderChange Stuck(Order order, TurnFacts facts, string what, string lead)
    {
        var message = new NewMessage(OrderFlow.Delegator(order, facts.Parent), MessageSender.System,
            $"Auftrag {order.Number} „{TextParts.OneLine(order.Title)}“ {what} und steckt fest.\n\n" +
            $"{lead}\n{TextParts.Quote(facts.Text)}\n\n{OrderFlow.WriteTo(facts.Name, order)}");
        return Parked(ParkReason.Stuck) with { Messages = [message] };
    }
}
