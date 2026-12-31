namespace FloorZero.Data;

public sealed class EventRejectedException(Exception inner)
    : Exception("The database refuses these events for good.", inner);
