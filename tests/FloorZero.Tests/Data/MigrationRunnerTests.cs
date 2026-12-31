using Dapper;
using FloorZero.Data;

namespace FloorZero.Tests.Data;

public sealed class MigrationRunnerTests : IAsyncLifetime
{
    // every test needs an untouched database
    private readonly DatabaseFixture _fixture = new();

    public ValueTask InitializeAsync() => _fixture.InitializeAsync();

    public ValueTask DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task Applies_all_migrations_to_empty_database()
    {
        var version = await ApplyAsync();

        var tables = await QueryAsync<string>("SELECT table_name FROM information_schema.tables WHERE table_schema = DATABASE()");
        Assert.Superset(
            new HashSet<string> { "companies", "users", "devices", "people", "accounts", "sessions", "events", "approvals", "usage", "standing_approvals" },
            tables.ToHashSet());
        Assert.Equal(Enumerable.Range(1, version), await QueryAsync<int>("SELECT version FROM schema_version ORDER BY version"));
    }

    [Fact]
    public async Task Second_run_changes_nothing()
    {
        const string history = "SELECT applied_at FROM schema_version ORDER BY version";
        var firstVersion = await ApplyAsync();
        var firstHistory = await QueryAsync<DateTime>(history);

        Assert.Equal(firstVersion, await ApplyAsync());
        Assert.Equal(firstHistory, await QueryAsync<DateTime>(history));
    }

    [Fact]
    public async Task Migrations_without_a_written_version_run_again()
    {
        var version = await ApplyAsync();
        await ExecuteAsync("DELETE FROM schema_version");

        Assert.Equal(version, await ApplyAsync());
    }

    [Fact]
    public async Task Two_hosts_starting_together_apply_once()
    {
        var versions = await Task.WhenAll(ApplyAsync(), ApplyAsync());

        Assert.Equal(versions[0], versions[1]);
        Assert.Equal(versions[0], Assert.Single(await QueryAsync<int>("SELECT COUNT(*) FROM schema_version")));
    }

    [Fact]
    public async Task Newer_schema_throws_schema_too_new()
    {
        await ApplyAsync();
        await ExecuteAsync("INSERT INTO schema_version (version, file_name) VALUES (9999, '9999_future.sql')");

        await Assert.ThrowsAsync<SchemaTooNewException>(ApplyAsync);
    }

    [Fact]
    public async Task Every_table_has_company_id()
    {
        await ApplyAsync();

        Assert.Empty(await QueryAsync<string>("""
            SELECT t.table_name
            FROM information_schema.tables t
            LEFT JOIN information_schema.columns c
                ON c.table_schema = t.table_schema AND c.table_name = t.table_name AND c.column_name = 'company_id'
            WHERE t.table_schema = DATABASE()
                AND t.table_name NOT IN ('companies', 'schema_version')
                AND c.column_name IS NULL
            """));
    }

    [Fact]
    public async Task Failed_migration_is_reported_with_its_file_name()
    {
        await ExecuteAsync("CREATE TABLE sessions (id INT PRIMARY KEY)");

        var failure = await Assert.ThrowsAsync<MigrationFailedException>(ApplyAsync);

        Assert.Contains("0001_base.sql", failure.Message, StringComparison.Ordinal);
        Assert.Empty(await QueryAsync<int>("SELECT version FROM schema_version"));
        Assert.Empty(await QueryAsync<int>("SELECT id FROM events"));

        await ExecuteAsync("DROP TABLE sessions");
        Assert.NotEqual(0, await ApplyAsync());
    }

    [Fact]
    public async Task Connection_without_database_name_is_reported()
    {
        var runner = new MigrationRunner(_fixture.WithoutDatabaseName);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(
            () => runner.ApplyAsync(TestContext.Current.CancellationToken));

        Assert.Contains("names a database", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Check_of_an_empty_database_creates_nothing()
    {
        var state = await CheckAsync();

        Assert.Equal(0, state.Current);
        Assert.False(state.IsCurrent);
        Assert.Empty(await QueryAsync<string>("SELECT table_name FROM information_schema.tables WHERE table_schema = DATABASE()"));
    }

    [Fact]
    public async Task Check_after_the_migrations_finds_nothing_to_do()
    {
        var version = await ApplyAsync();

        Assert.Equal(new SchemaState(version, version), await CheckAsync());
    }

    [Fact]
    public async Task Check_of_a_newer_schema_throws_schema_too_new()
    {
        await ApplyAsync();
        await ExecuteAsync("INSERT INTO schema_version (version, file_name) VALUES (9999, '9999_future.sql')");

        await Assert.ThrowsAsync<SchemaTooNewException>(CheckAsync);
    }

    [Fact]
    public async Task Check_without_database_name_is_reported()
    {
        var runner = new MigrationRunner(_fixture.WithoutDatabaseName);

        await Assert.ThrowsAsync<InvalidOperationException>(() => runner.CheckAsync(TestContext.Current.CancellationToken));
    }

    private Task<SchemaState> CheckAsync() =>
        new MigrationRunner(_fixture.Database).CheckAsync(TestContext.Current.CancellationToken);

    private Task<int> ApplyAsync() =>
        new MigrationRunner(_fixture.Database).ApplyAsync(TestContext.Current.CancellationToken);

    private async Task<IReadOnlyList<T>> QueryAsync<T>(string sql)
    {
        await using var connection = await _fixture.Database.OpenAsync(TestContext.Current.CancellationToken);
        return (await connection.QueryAsync<T>(sql)).AsList();
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = await _fixture.Database.OpenAsync(TestContext.Current.CancellationToken);
        await connection.ExecuteAsync(sql);
    }
}
