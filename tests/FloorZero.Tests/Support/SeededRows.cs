using FloorZero.Core.Sessions;

namespace FloorZero.Tests.Support;

internal sealed record SessionRow(SessionOwner Owner, SessionState State);

internal sealed record ApprovalRow(Guid SessionId, bool? Granted, bool Told);

internal sealed record CostRow(Guid SessionId, decimal Usd, DateTimeOffset At);
