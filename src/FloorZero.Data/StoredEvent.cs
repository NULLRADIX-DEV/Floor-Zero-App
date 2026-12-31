using FloorZero.Core.Events;

namespace FloorZero.Data;

public sealed record StoredEvent(long Id, FloorEvent Event);
