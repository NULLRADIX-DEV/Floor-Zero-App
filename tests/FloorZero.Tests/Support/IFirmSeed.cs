using FloorZero.Core.Sessions;

namespace FloorZero.Tests.Support;

// What the other tables bring
public interface IFirmSeed
{
    Task AddSessionAsync(Guid id, Guid deviceId, SessionOwner owner, SessionState state);

    Task AddApprovalAsync(Guid sessionId, bool? granted);

    Task AddCostAsync(Guid sessionId, decimal usd);

    // The session has read its decisions
    Task TellAsync(Guid sessionId);
}
