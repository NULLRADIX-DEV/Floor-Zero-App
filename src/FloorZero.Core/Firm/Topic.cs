namespace FloorZero.Core.Firm;

public sealed record Topic(Guid Id, long Number, string Title, Guid PersonId, Guid DeviceId, PlanGate Plan)
{
    public Guid? SessionId { get; init; }

    public DateTimeOffset? NotBefore { get; init; }

    public bool Held { get; init; }
}

public sealed record NewTopic(string Title, Guid PersonId, Guid DeviceId, string CeoText, PlanGate Plan)
{
    // Set by a sender that may send twice, the second time gives the first row
    public Guid? Id { get; init; }
}
