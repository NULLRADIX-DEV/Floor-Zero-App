using FloorZero.Host;
using MySqlConnector;

namespace FloorZero.Tests.Host;

public sealed class SetupDatabaseTests
{
    [Theory]
    [InlineData("Server=127.0.0.1;Port=1;User ID=floor;Password=invented-secret;Database=floor;Connection Timeout=2", "Datenbank-Server ist nicht erreichbar")]
    [InlineData("Server=127.0.0.1;invented-secret", "ungültig")]
    [InlineData("invented-secret=1", "ungültig")]
    public async Task Wrong_connection_is_reported_without_details(string connection, string expected)
    {
        var error = await Assert.ThrowsAsync<HostException>(
            () => new SetupDatabase().CheckAsync(connection, TestContext.Current.CancellationToken));

        Assert.Contains(expected, error.Message);
        Assert.Null(error.InnerException);
        Assert.DoesNotContain("invented-secret", error.ToString());
    }

    [Theory]
    [InlineData(MySqlErrorCode.UnableToConnectToHost, "nicht erreichbar. Bitte Server, Port und Netzwerk prüfen.")]
    [InlineData(MySqlErrorCode.AccessDenied, "Benutzer, Passwort oder Name der Datenbank stimmt nicht")]
    [InlineData(MySqlErrorCode.DatabaseAccessDenied, "Benutzer, Passwort oder Name der Datenbank stimmt nicht")]
    [InlineData(MySqlErrorCode.UnknownDatabase, "Benutzer, Passwort oder Name der Datenbank stimmt nicht")]
    [InlineData(MySqlErrorCode.TableAccessDenied, "otherwise")]
    public void Error_code_decides_the_text(MySqlErrorCode code, string expected) =>
        Assert.Contains(expected, DatabaseFailure.For(code, "otherwise"));

    [Fact]
    public void Busy_migration_lock_is_said() =>
        Assert.Contains("Ein anderes Gerät richtet die Datenbank gerade ein", DatabaseFailure.For(new TimeoutException(), "otherwise"));
}
