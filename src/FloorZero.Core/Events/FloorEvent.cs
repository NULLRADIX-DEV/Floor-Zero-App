namespace FloorZero.Core.Events;

public sealed record FloorEvent(Guid Uid, Guid CompanyId, Guid DeviceId, Guid? PersonId, Guid? OrderId, Guid? SessionId,
    string Kind, string Summary, string? Detail, DateTimeOffset At)
{
    // Its summary is the amount in USD, the event goes into the usage too
    public const string CostKind = "cost";
}
