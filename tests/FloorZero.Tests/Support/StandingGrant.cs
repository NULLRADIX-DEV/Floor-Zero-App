using FloorZero.Core.Guarding;
using FloorZero.Data;

namespace FloorZero.Tests.Support;

public static class StandingGrant
{
    public static async Task GrantAsync(this StandingApprovals standing, Database db, Guid approvalId, CancellationToken ct,
        params StandingKind[] kinds)
    {
        await using var connection = await db.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await standing.AddAsync(transaction, kinds, approvalId, ct);
        await transaction.CommitAsync(ct);
    }
}
