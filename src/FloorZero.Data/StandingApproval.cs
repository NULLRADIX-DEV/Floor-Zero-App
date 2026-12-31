using FloorZero.Core.Guarding;

namespace FloorZero.Data;

public sealed record StandingApproval(Guid Id, StandingKind Kind, DateTimeOffset CreatedAt);
