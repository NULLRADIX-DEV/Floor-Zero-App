using FloorZero.Core.Sessions;

namespace FloorZero.Tests.Support;

public sealed partial class FakeFirm : IFirmSeed
{
    public Task AddSessionAsync(Guid id, Guid deviceId, SessionOwner owner, SessionState state) =>
        CallAsync((memory, _) =>
        {
            memory.RequirePerson(owner.PersonId);
            if (owner.TopicId is { } topic) memory.RequireTopic(topic);
            if (owner.OrderId is { } order) memory.RequireOrder(order);
            memory.Sessions.Add(id, new SessionRow(owner, state));
        }, CancellationToken.None);

    public Task AddApprovalAsync(Guid sessionId, bool? granted) =>
        CallAsync((memory, _) =>
        {
            memory.RequireSession(sessionId);
            memory.Approvals.Add(new ApprovalRow(sessionId, granted, Told: false));
        }, CancellationToken.None);

    public Task AddCostAsync(Guid sessionId, decimal usd) =>
        CallAsync((memory, now) =>
        {
            memory.RequireSession(sessionId);
            memory.Costs.Add(new CostRow(sessionId, usd, now));
        }, CancellationToken.None);

    public Task TellAsync(Guid sessionId) =>
        CallAsync((memory, _) =>
        {
            for (var index = 0; index < memory.Approvals.Count; index++)
            {
                var approval = memory.Approvals[index];
                if (approval.SessionId == sessionId && approval.Granted is not null)
                    memory.Approvals[index] = approval with { Told = true };
            }
        }, CancellationToken.None);
}
