using System.Reflection;
using Dapper;
using FloorZero.Data;
using FloorZero.Tests.Support;
using MySqlConnector;

namespace FloorZero.Tests.Data;

public sealed class EventStoreFaultTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(MySqlErrorCode.DataTooLong, true)]
    [InlineData(MySqlErrorCode.TruncatedWrongValueForField, true)]
    [InlineData(MySqlErrorCode.ColumnCannotBeNull, true)]
    [InlineData(MySqlErrorCode.NoDefaultForField, false)]
    [InlineData(MySqlErrorCode.NoSuchTable, false)]
    [InlineData(MySqlErrorCode.LockDeadlock, false)]
    [InlineData(MySqlErrorCode.AccessDenied, false)]
    public void Only_data_errors_are_refused_for_good(MySqlErrorCode code, bool dataError)
    {
        Assert.Equal(dataError, EventStore.IsDataError(code));
    }

    [Theory]
    [InlineData(MySqlErrorCode.LockDeadlock, true)]
    [InlineData(MySqlErrorCode.LockWaitTimeout, true)]
    [InlineData(MySqlErrorCode.DataTooLong, false)]
    [InlineData(MySqlErrorCode.NoSuchTable, false)]
    public void Only_lock_conflicts_are_retried(MySqlErrorCode code, bool retried)
    {
        Assert.Equal(retried, EventStore.IsLockConflict(code));
    }

    [Theory]
    [InlineData("42S22", true)]
    [InlineData("42S02", true)]
    [InlineData("40001", true)]
    [InlineData("HY000", true)]
    [InlineData("08004", false)]
    [InlineData("08S01", false)]
    [InlineData("28000", false)]
    [InlineData(null, false)]
    public void Server_that_answers_with_a_statement_error_is_there(string? state, bool statementError)
    {
        Assert.Equal(statementError, EventStore.IsStatementError(new SampleDatabaseException("no", state)));
    }

    [Theory]
    [InlineData(MySqlErrorCode.HostIsBlocked)]
    [InlineData(MySqlErrorCode.HostNotPrivileged)]
    [InlineData(MySqlErrorCode.DatabaseAccessDenied)]
    [InlineData(MySqlErrorCode.UnknownDatabase)]
    [InlineData(MySqlErrorCode.TooManyUserConnections)]
    [InlineData(MySqlErrorCode.UserLimitReached)]
    public void Server_that_refuses_at_the_door_is_not_there(MySqlErrorCode code)
    {
        // Only the driver makes this exception
        var refused = (MySqlException)Activator.CreateInstance(
            typeof(MySqlException), BindingFlags.Instance | BindingFlags.NonPublic, null, [code, "HY000", "refused"], null)!;

        Assert.False(EventStore.IsStatementError(refused));
    }

    [Fact]
    public async Task Real_server_tells_a_statement_error_from_no_access()
    {
        var db = await fixture.OpenAsync(Ct);
        await using var connection = await db.OpenAsync(Ct);
        var server = new MySqlConnectionStringBuilder(fixture.ConnectionString);

        var statement = await Assert.ThrowsAsync<MySqlException>(() => connection.ExecuteAsync("SELECT nothing_like_this"));
        server.Password += "x";
        var password = await Assert.ThrowsAsync<MySqlException>(() => new Database(server.ConnectionString).OpenAsync(Ct));
        server.ConnectionString = fixture.ConnectionString;
        server.Database = "fz_test_missing";
        var database = await Assert.ThrowsAsync<MySqlException>(() => new Database(server.ConnectionString).OpenAsync(Ct));

        Assert.Equal(
            (true, false, false),
            (EventStore.IsStatementError(statement), EventStore.IsStatementError(password), EventStore.IsStatementError(database)));
    }

    [Fact]
    public async Task Missing_table_is_not_a_data_error()
    {
        var db = await fixture.OpenAsync(Ct);
        await using (var connection = await db.OpenAsync(Ct))
        {
            await connection.ExecuteAsync(new CommandDefinition("DROP TABLE events", cancellationToken: Ct));
        }

        await Assert.ThrowsAsync<MySqlException>(() => new EventStore(db).AppendAsync([EventSamples.Create()], Ct));
    }
}
