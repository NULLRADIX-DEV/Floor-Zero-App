using FloorZero.Core.Events;

namespace FloorZero.Data;

internal sealed record EventRow(long Id, Guid Uid, Guid CompanyId, Guid DeviceId, Guid? PersonId, Guid? OrderId, Guid? SessionId,
    string Kind, string Summary, string? Detail, DateTime At)
{
    // The two texts can be asked for in part
    public static string Select(string summary = "summary", string detail = "detail") => $"""
        SELECT id AS Id, uid AS Uid, company_id AS CompanyId, device_id AS DeviceId, person_id AS PersonId,
               order_id AS OrderId, session_id AS SessionId, kind AS Kind, {summary} AS Summary, {detail} AS Detail, at AS At
        FROM events
        """;

    public StoredEvent ToStored() => new(Id, new FloorEvent(Uid, CompanyId, DeviceId, PersonId, OrderId, SessionId, Kind, Summary,
        Detail, new DateTimeOffset(At, TimeSpan.Zero)));
}
