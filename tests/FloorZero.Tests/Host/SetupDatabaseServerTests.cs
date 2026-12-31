using Dapper;
using FloorZero.Data;
using FloorZero.Host;
using FloorZero.Tests.Data;
using FloorZero.Tests.Support;
using MySqlConnector;

namespace FloorZero.Tests.Host;

public sealed class SetupDatabaseServerTests : IAsyncLifetime
{
    private readonly DatabaseFixture _fixture = new();

    public ValueTask InitializeAsync() => _fixture.InitializeAsync();

    public ValueTask DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task Newer_schema_asks_for_an_update()
    {
        var ct = TestContext.Current.CancellationToken;
        var database = await _fixture.OpenAsync(ct);
        await using var connection = await database.OpenAsync(ct);
        await connection.ExecuteAsync("INSERT INTO schema_version (version, file_name) VALUES (9999, '9999_future.sql')");

        var error = await Assert.ThrowsAsync<HostException>(() => new SetupDatabase().CheckAsync(_fixture.ConnectionString, ct));

        Assert.Contains("aktualisieren", error.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Wrong_password_or_database_name_is_not_called_unreachable(bool wrongPassword)
    {
        var builder = new MySqlConnectionStringBuilder(_fixture.ConnectionString);
        if (wrongPassword)
        {
            builder.Password = "invented-secret";
        }
        else
        {
            builder.Database = "fz_invented_missing";
        }

        var error = await Assert.ThrowsAsync<HostException>(
            () => new SetupDatabase().CheckAsync(builder.ConnectionString, TestContext.Current.CancellationToken));

        Assert.Contains("Benutzer, Passwort oder Name der Datenbank stimmt nicht", error.Message);
        Assert.Null(error.InnerException);
        Assert.DoesNotContain("invented", error.ToString());
    }

    [Fact]
    public async Task Unknown_company_among_several_sends_to_setup()
    {
        var ct = TestContext.Current.CancellationToken;
        var database = await _fixture.OpenAsync(ct);
        await CompanySeed.AddCompanyAsync(database, ct);
        await CompanySeed.AddCompanyAsync(database, ct);

        var error = await Assert.ThrowsAsync<HostException>(() => new SetupDatabase().EnsureCompanyAsync(
            _fixture.ConnectionString, new Company(Guid.CreateVersion7(), "Acme"), ct));

        Assert.Contains("floorzero setup", error.Message);
    }
}
