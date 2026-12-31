using FloorZero.Data;
using FloorZero.Host;

namespace FloorZero.Tests.Support;

public sealed class FakeSetupDatabase : ISetupDatabase
{
    public SchemaState State { get; set; } = new(1, 1);

    public int FailingChecks { get; set; }

    public List<string> Checked { get; } = [];

    public List<string> Applied { get; } = [];

    public List<Company> Companies { get; } = [];

    // Another device adds it while the questions are answered
    public Company? AddedMeanwhile { get; set; }

    public Task<SchemaState> CheckAsync(string connectionString, CancellationToken ct)
    {
        Checked.Add(connectionString);
        return FailingChecks-- > 0
            ? throw new HostException("Die Datenbankverbindung ist ungültig.")
            : Task.FromResult(State);
    }

    public Task ApplyAsync(string connectionString, CancellationToken ct)
    {
        Applied.Add(connectionString);
        State = State with { Current = State.Supported };
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Company>> ListCompaniesAsync(string connectionString, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Company>>([.. Companies]);

    public Task<Company> EnsureCompanyAsync(string connectionString, Company candidate, CancellationToken ct)
    {
        if (AddedMeanwhile is { } other)
        {
            Companies.Add(other);
        }

        if (Companies.Count == 0)
        {
            Companies.Add(candidate);
        }

        return Task.FromResult(Companies.FirstOrDefault(company => company.Id == candidate.Id) ?? Companies.Single());
    }
}
