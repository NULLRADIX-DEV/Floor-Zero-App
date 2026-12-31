using FloorZero.Core.Firm;

namespace FloorZero.Tests.Support;

public static class FirmSamples
{
    public static readonly DateTimeOffset Now = new(2030, 1, 15, 12, 0, 0, TimeSpan.Zero);
    public static readonly Guid Here = Guid.NewGuid();
    public static readonly Guid Elsewhere = Guid.NewGuid();
    public const string Commit = "1111111111111111111111111111111111111111";

    public static Person Person(string role) => new(Guid.NewGuid(), role, role, "sonnet");

    public static IReadOnlyList<Person> Team() => [.. FirmTemplate.People.Select(p => new Person(Guid.NewGuid(), p.Role, p.Name, p.Model))];

    public static Topic Topic() => new(Guid.NewGuid(), 1, "Shop", Guid.NewGuid(), Here, PlanGate.None);

    public static Order Order(Topic topic, OrderState state = OrderState.Waiting) =>
        new(Guid.NewGuid(), 7, topic.Id, null, OrderKind.Work, OrderPlace.Worktree, null, null, Here, Guid.NewGuid(), Guid.NewGuid(),
            "Titel", "Text", "Auftrag", state, Now.AddHours(-2), Now.AddHours(-1));

    public static Order Review(Order order, ReviewCheck check, ReviewVerdict? verdict = null, string commit = Commit) =>
        order with
        {
            Id = Guid.NewGuid(),
            ParentId = order.Id,
            Kind = OrderKind.Review,
            PersonId = Guid.NewGuid(),
            State = verdict is null ? OrderState.Waiting : OrderState.Done,
            Check = check,
            Commit = commit,
            Verdict = verdict,
            CreatedAt = Now.AddMinutes(-30),
            ChangedAt = Now.AddMinutes(-10),
        };
}
