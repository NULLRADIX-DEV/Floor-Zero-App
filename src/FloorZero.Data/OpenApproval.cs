namespace FloorZero.Data;

public sealed record OpenApproval(Guid Id, Guid SessionId, string Summary, DateTimeOffset CreatedAt, IReadOnlyList<RequestedKind> Kinds);
