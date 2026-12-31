using Dapper;
using MySqlConnector;

namespace FloorZero.Data;

public sealed class MigrationRunner(Database db)
{
    private const string CreateVersionTable = """
        CREATE TABLE IF NOT EXISTS schema_version (
            version INT NOT NULL PRIMARY KEY,
            file_name VARCHAR(200) NOT NULL,
            applied_at DATETIME(6) NOT NULL DEFAULT (UTC_TIMESTAMP(6))
        ) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
        """;

    public async Task<int> ApplyAsync(CancellationToken ct)
    {
        var migrations = Migration.LoadAll();
        var supported = migrations[^1].Version;

        await using var connection = await db.OpenAsync(ct);
        await using var migrationLock = await MigrationLock.AcquireAsync(connection, ct);

        await connection.ExecuteAsync(new CommandDefinition(CreateVersionTable, cancellationToken: ct));
        var current = await ReadVersionAsync(connection, supported, ct);
        foreach (var migration in migrations.Where(migration => migration.Version > current))
        {
            await ApplyAsync(connection, migration, ct);
        }

        return supported;
    }

    public async Task<SchemaState> CheckAsync(CancellationToken ct)
    {
        var supported = Migration.LoadAll()[^1].Version;

        await using var connection = await db.OpenAsync(ct);
        if (string.IsNullOrEmpty(connection.Database))
        {
            throw new InvalidOperationException("Check that the connection names a database.");
        }

        var hasVersions = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name = 'schema_version'",
            cancellationToken: ct));
        var current = hasVersions ? await ReadVersionAsync(connection, supported, ct) : 0;
        return new SchemaState(current, supported);
    }

    private static async Task<int> ReadVersionAsync(MySqlConnection connection, int supported, CancellationToken ct)
    {
        var current = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COALESCE(MAX(version), 0) FROM schema_version", cancellationToken: ct));
        return current > supported ? throw new SchemaTooNewException(current, supported) : current;
    }

    private static async Task ApplyAsync(MySqlConnection connection, Migration migration, CancellationToken ct)
    {
        try
        {
            await connection.ExecuteAsync(new CommandDefinition(migration.Sql, commandTimeout: 0, cancellationToken: ct));
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO schema_version (version, file_name) VALUES (@Version, @FileName)", migration, cancellationToken: ct));
        }
        catch (MySqlException exception)
        {
            throw new MigrationFailedException(migration.FileName, exception);
        }
    }
}
