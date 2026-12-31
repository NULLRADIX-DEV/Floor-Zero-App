using FloorZero.Data;

namespace FloorZero.Host;

public sealed class SetupDatabase : ISetupDatabase
{
    private const string Invalid = "Die Datenbankverbindung ist ungültig oder die Datenbank ist nicht erreichbar.";
    private const string NotSetUp = "Die Datenbank ließ sich nicht einrichten. Darf der Benutzer Tabellen anlegen?";
    private const string NoCompanies =
        "Die Firmen in der Datenbank ließen sich nicht lesen. Darf der Benutzer lesen? Gespeichert wurde nichts.";
    private const string NoCompanyAdded =
        "Die Firma ließ sich nicht in der Datenbank anlegen. Gespeichert wurde nichts, bitte floorzero setup neu ausführen.";

    public Task<SchemaState> CheckAsync(string connectionString, CancellationToken ct) =>
        ReportAsync(connectionString, database => new MigrationRunner(database).CheckAsync(ct), Invalid);

    public Task ApplyAsync(string connectionString, CancellationToken ct) =>
        ReportAsync(connectionString, database => new MigrationRunner(database).ApplyAsync(ct), NotSetUp);

    public Task<IReadOnlyList<Company>> ListCompaniesAsync(string connectionString, CancellationToken ct) =>
        ReportAsync(connectionString, database => new CompanyStore(database).ListAsync(ct), NoCompanies);

    public Task<Company> EnsureCompanyAsync(string connectionString, Company candidate, CancellationToken ct) =>
        ReportAsync(connectionString, database => new CompanyStore(database).EnsureAsync(candidate, ct), NoCompanyAdded);

    private static async Task<T> ReportAsync<T>(string connectionString, Func<Database, Task<T>> action, string failure)
    {
        try
        {
            return await action(new Database(connectionString));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new HostException(DatabaseFailure.For(exception, failure));
        }
    }
}
