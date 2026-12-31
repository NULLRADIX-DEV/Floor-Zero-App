using System.Data;
using Dapper;
using MySqlConnector;

namespace FloorZero.Data;

internal sealed class MigrationLock : IAsyncDisposable
{
    // lock names are server-wide
    private const string Name = "CONCAT(DATABASE(), '.migrations')";
    private const int WaitSeconds = 120;

    private readonly MySqlConnection _connection;

    private MigrationLock(MySqlConnection connection) => _connection = connection;

    public static async Task<MigrationLock> AcquireAsync(MySqlConnection connection, CancellationToken ct)
    {
        var acquired = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(
            $"SELECT GET_LOCK({Name}, {WaitSeconds})", commandTimeout: WaitSeconds + 30, cancellationToken: ct));

        return acquired switch
        {
            1 => new MigrationLock(connection),
            0 => throw new TimeoutException($"Another host is still migrating the database after {WaitSeconds} seconds."),
            _ => throw new InvalidOperationException("The migration lock could not be taken. Check that the connection names a database."),
        };
    }

    public async ValueTask DisposeAsync()
    {
        // a lost connection has already released the lock
        if (_connection.State == ConnectionState.Open)
        {
            await _connection.ExecuteAsync($"DO RELEASE_LOCK({Name})");
        }
    }
}
