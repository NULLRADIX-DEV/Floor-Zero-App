using System.Collections.ObjectModel;

namespace FloorZero.Core.Firm;

// Topics: those of all orders. Orders, each once: every open one, and all reviews of an order in review
public sealed record FirmSnapshot(DateTimeOffset Now, bool AlarmOpen, IReadOnlyList<Person> People, IReadOnlyList<Topic> Topics,
    IReadOnlyList<Order> Orders)
{
    // Newest undelivered message by topic or order
    public IReadOnlyDictionary<Guid, DateTimeOffset> Mail { get; init; } = ReadOnlyDictionary<Guid, DateTimeOffset>.Empty;

    // Newest message of the CEO or the delegator by order, delivered or not
    public IReadOnlyDictionary<Guid, DateTimeOffset> WordAt { get; init; } = ReadOnlyDictionary<Guid, DateTimeOffset>.Empty;

    // Orders with an undelivered message of the CEO
    public IReadOnlySet<Guid> CeoMail { get; init; } = ReadOnlySet<Guid>.Empty;

    // Topics with an undelivered message the CEO typed on this device
    public IReadOnlySet<Guid> CalledHere { get; init; } = ReadOnlySet<Guid>.Empty;

    // Orders with an open blocking question or an open approval
    public IReadOnlySet<Guid> AwaitingCeo { get; init; } = ReadOnlySet<Guid>.Empty;

    // Topics and orders with a decision their session has not read
    public IReadOnlySet<Guid> Decided { get; init; } = ReadOnlySet<Guid>.Empty;

    // Topics whose session row says running or parked
    public IReadOnlySet<Guid> Interrupted { get; init; } = ReadOnlySet<Guid>.Empty;

    // Dollars by topic since the last word of the CEO
    public IReadOnlyDictionary<Guid, decimal> Spent { get; init; } = ReadOnlyDictionary<Guid, decimal>.Empty;

    public IReadOnlyDictionary<Guid, DateTimeOffset> DevicesSeen { get; init; } = ReadOnlyDictionary<Guid, DateTimeOffset>.Empty;

    public IReadOnlyDictionary<Guid, string> DeviceNames { get; init; } = ReadOnlyDictionary<Guid, string>.Empty;
}
