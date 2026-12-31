using FloorZero.Core.Events;

namespace FloorZero.Tests.Support;

public static class EventSamples
{
    public static readonly DateTimeOffset Moment = new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero).AddTicks(1234560);

    public static FloorEvent Create(Guid? companyId = null, string summary = "hello", string? detail = null, Guid? uid = null,
        DateTimeOffset? at = null) =>
        new(uid ?? Guid.NewGuid(), companyId ?? Guid.NewGuid(), Guid.NewGuid(), null, null, null, "text", summary, detail, at ?? Moment);
}
