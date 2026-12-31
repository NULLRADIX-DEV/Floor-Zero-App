using MySqlConnector;

namespace FloorZero.Data;

public sealed class Database(string connectionString)
{
    private readonly string _connectionString = new MySqlConnectionStringBuilder(connectionString)
    {
        GuidFormat = MySqlGuidFormat.Binary16,
        DateTimeKind = MySqlDateTimeKind.Utc,
    }.ConnectionString;

    public async Task<MySqlConnection> OpenAsync(CancellationToken ct)
    {
        var connection = new MySqlConnection(_connectionString);
        try
        {
            await connection.OpenAsync(ct);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
