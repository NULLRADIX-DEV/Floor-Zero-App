using Dapper;
using FloorZero.Data;
using MySqlConnector;

namespace FloorZero.Tests.Data;

public sealed class DatabaseFixture : IAsyncLifetime
{
    private const string ServerVariable = "FLOORZERO_TEST_DB";

    private readonly string? _server = Environment.GetEnvironmentVariable(ServerVariable);
    private readonly string _name = $"fz_test_{Guid.NewGuid():N}";

    public string ConnectionString
    {
        get
        {
            RequireServer();
            return new MySqlConnectionStringBuilder(_server!) { Database = _name }.ConnectionString;
        }
    }

    public Database Database => new(ConnectionString);

    public Database WithoutDatabaseName
    {
        get
        {
            RequireServer();
            return new Database(_server!);
        }
    }

    public ValueTask InitializeAsync() => ExecuteOnServerAsync($"CREATE DATABASE {_name} CHARACTER SET utf8mb4");

    public ValueTask DisposeAsync() => ExecuteOnServerAsync($"DROP DATABASE IF EXISTS {_name}");

    private async ValueTask ExecuteOnServerAsync(string sql)
    {
        if (string.IsNullOrEmpty(_server))
        {
            return;
        }

        await using var connection = new MySqlConnection(_server);
        await connection.ExecuteAsync(sql);
    }

    private void RequireServer()
    {
        var reason = $"{ServerVariable} is not set";
        var required = OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("CI") == "true";

        Assert.False(required && string.IsNullOrEmpty(_server), reason);
        Assert.SkipWhen(string.IsNullOrEmpty(_server), reason);
    }
}
