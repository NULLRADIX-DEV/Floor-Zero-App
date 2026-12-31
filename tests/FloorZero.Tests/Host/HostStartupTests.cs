using FloorZero.Data;
using FloorZero.Host;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Host;

[Collection(typeof(EnvironmentCollection))]
public sealed class HostStartupTests : IDisposable
{
    private const string Password = "hunter2-test";
    private const string Unreachable = $"Server=127.0.0.1;Port=1;User ID=floor;Password={Password};Database=zero;Connection Timeout=2";

    private readonly FloorZeroHome _home = new();
    private readonly MemoryConnectionStringStore _connections = new();
    private readonly FakeSetupDatabase _database = new();

    public HostStartupTests() => _connections.Save(Unreachable);

    public void Dispose() => _home.Dispose();

    [Fact]
    public async Task Without_setup_nothing_starts() =>
        Assert.Contains("floorzero setup", (await FailAsync(_database)).Message);

    [Fact]
    public async Task Without_a_connection_nothing_starts()
    {
        new HostSettingsFile().Write(SettingsSamples.Create());

        var startup = new HostStartup(new MemoryConnectionStringStore(), _database);

        var failure = await Assert.ThrowsAsync<HostException>(() => startup.OpenAsync(TestContext.Current.CancellationToken));
        Assert.Contains("floorzero setup", failure.Message);
        Assert.Empty(_database.Checked);
    }

    [Fact]
    public async Task Newer_schema_stops_with_update_message()
    {
        new HostSettingsFile().Write(SettingsSamples.Create());

        var failure = await FailAsync(new NewerSchema());

        Assert.Contains("aktualisieren", failure.Message);
    }

    [Fact]
    public async Task Old_schema_is_not_migrated()
    {
        new HostSettingsFile().Write(SettingsSamples.Create());
        _database.State = new SchemaState(1, 2);

        var failure = await FailAsync(_database);

        Assert.Equal("Bitte einmal `floorzero setup` ausführen.", failure.Message);
        Assert.Empty(_database.Applied);
    }

    [Fact]
    public async Task Database_missing_at_start_stops_with_clear_message()
    {
        new HostSettingsFile().Write(SettingsSamples.Create());

        var failure = await FailAsync(new SetupDatabase());

        Assert.Contains("nicht erreichbar", failure.Message);
        Assert.DoesNotContain(Password, failure.ToString());
    }

    [Fact]
    public async Task Current_schema_gives_the_settings()
    {
        var settings = SettingsSamples.Create();
        new HostSettingsFile().Write(settings);

        var opened = await new HostStartup(_connections, _database).OpenAsync(TestContext.Current.CancellationToken);

        Assert.Equal(settings.DeviceId, opened.Settings.DeviceId);
        Assert.Equal([Unreachable], _database.Checked);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task List_of_names_that_was_never_confirmed_stops_the_start(int list)
    {
        var settings = SettingsSamples.Create();
        new HostSettingsFile().Write(list switch
        {
            0 => settings with { BlockedServers = null },
            1 => settings with { PublishServers = null },
            _ => settings with { PublishPrograms = null },
        });

        var failure = await FailAsync(_database);

        Assert.Equal("Gesperrte Server und Plattformen sind noch nicht bestätigt. Bitte einmal `floorzero setup` ausführen.", failure.Message);
    }

    private Task<HostException> FailAsync(ISetupDatabase database) => Assert.ThrowsAsync<HostException>(
        () => new HostStartup(_connections, database).OpenAsync(TestContext.Current.CancellationToken));

    // What SetupDatabase throws for a schema from the future
    private sealed class NewerSchema : ISetupDatabase
    {
        public Task<SchemaState> CheckAsync(string connectionString, CancellationToken ct) =>
            throw new HostException("Das Datenbankschema ist neuer als dieses Floor Zero. Bitte Floor Zero aktualisieren.");

        public Task ApplyAsync(string connectionString, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<Company>> ListCompaniesAsync(string connectionString, CancellationToken ct) => throw new NotSupportedException();

        public Task<Company> EnsureCompanyAsync(string connectionString, Company candidate, CancellationToken ct) => throw new NotSupportedException();
    }
}
