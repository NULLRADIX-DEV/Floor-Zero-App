using FloorZero.Data;

namespace FloorZero.Host;

public interface ISetupDatabase
{
    Task<SchemaState> CheckAsync(string connectionString, CancellationToken ct);

    Task ApplyAsync(string connectionString, CancellationToken ct);

    Task<IReadOnlyList<Company>> ListCompaniesAsync(string connectionString, CancellationToken ct);

    // Returns the company that stands in the database
    Task<Company> EnsureCompanyAsync(string connectionString, Company candidate, CancellationToken ct);
}
