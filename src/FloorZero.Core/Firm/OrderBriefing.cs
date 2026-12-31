namespace FloorZero.Core.Firm;

// Earlier: delivered messages of the order, in a review also those to the reviewed order
public sealed record OrderBriefing(Order Order, Person DelegatedBy, IReadOnlyList<Person> People, Project? Project, string? PlanMarkdown,
    Order? Reviewed, IReadOnlyList<Message> Earlier);
