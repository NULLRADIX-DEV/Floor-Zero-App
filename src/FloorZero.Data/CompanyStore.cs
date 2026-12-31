using Dapper;
using MySqlConnector;

namespace FloorZero.Data;

public sealed class CompanyStore(Database db)
{
    public async Task<IReadOnlyList<Company>> ListAsync(CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        return await ReadAsync(connection, ct);
    }

    // The candidate if it is in the table or the table was empty, else the only company
    public async Task<Company> EnsureAsync(Company candidate, CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        await using var migrationLock = await MigrationLock.AcquireAsync(connection, ct);
        var companies = await ReadAsync(connection, ct);
        if (companies.Count == 0)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO companies (id, name) VALUES (@Id, @Name)", candidate, cancellationToken: ct));
            companies = await ReadAsync(connection, ct);
        }

        return companies.FirstOrDefault(company => company.Id == candidate.Id)
            ?? (companies.Count == 1 ? companies[0] : throw new CompanyUnknownException());
    }

    private static async Task<IReadOnlyList<Company>> ReadAsync(MySqlConnection connection, CancellationToken ct)
    {
        var rows = await connection.QueryAsync<(Guid Id, string Name)>(new CommandDefinition(
            "SELECT id, name FROM companies ORDER BY created_at, id", cancellationToken: ct));
        return rows.Select(row => new Company(row.Id, row.Name)).ToList();
    }
}
