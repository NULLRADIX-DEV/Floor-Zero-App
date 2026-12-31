using Dapper;
using FloorZero.Data;
using MySqlConnector;

namespace FloorZero.Tests.Support;

// Counts the rows the server touches for a query, on one connection that keeps its counters
public sealed class RowsRead(string connectionString)
{
    public Database Database { get; } = new(new MySqlConnectionStringBuilder(connectionString)
    {
        MaximumPoolSize = 1,
        ConnectionReset = false,
    }.ConnectionString);

    public async Task<long> ByAsync(Func<Task> query, CancellationToken ct)
    {
        // Reading the counters counts too
        var first = await TotalAsync(ct);
        var second = await TotalAsync(ct);
        await query();
        var third = await TotalAsync(ct);
        return third - second - (second - first);
    }

    private async Task<long> TotalAsync(CancellationToken ct)
    {
        await using var connection = await Database.OpenAsync(ct);
        var counters = await connection.QueryAsync<(string Name, long Value)>(new CommandDefinition("""
            SHOW SESSION STATUS WHERE Variable_name LIKE 'Handler_read%' OR Variable_name = 'Handler_icp_attempts'
            """, cancellationToken: ct));
        return counters.Sum(counter => counter.Value);
    }
}
