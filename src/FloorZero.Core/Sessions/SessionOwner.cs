namespace FloorZero.Core.Sessions;

public sealed record SessionOwner(Guid? PersonId, Guid? TopicId, Guid? OrderId);
