using FloorZero.Data;
using FloorZero.Host;
using FloorZero.Host.Commands;
using FloorZero.Tests.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Host;

[Collection(typeof(EnvironmentCollection))]
public sealed class SetupCompanyTests : IAsyncLifetime
{
    private readonly DatabaseFixture _fixture = new();
    private readonly TempFolder _folder = new();

    public ValueTask InitializeAsync() => _fixture.InitializeAsync();

    public async ValueTask DisposeAsync()
    {
        _folder.Dispose();
        await _fixture.DisposeAsync();
    }

    [Fact]
    public async Task Second_setup_on_an_empty_home_gets_the_same_company()
    {
        var connection = _fixture.ConnectionString;

        var first = await SetUpInAFreshHomeAsync(connection, "j");
        var second = await SetUpInAFreshHomeAsync(connection);

        Assert.Equal(first.CompanyId, second.CompanyId);
        Assert.NotEqual(first.DeviceId, second.DeviceId);
        var companies = await new CompanyStore(_fixture.Database).ListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(first.CompanyId, Assert.Single(companies).Id);
    }

    private async Task<HostSettings> SetUpInAFreshHomeAsync(string connection, params string[] migrate)
    {
        using var home = new FloorZeroHome();
        var connections = MemoryConnectionStringStore.ForThisSystem();
        connections.Save(connection);
        var input = SetupAnswers.Lines(
            ["", "", "", "", .. migrate, .. SetupAnswers.Values(_folder.Path), .. SetupAnswers.Account(_folder.Path)]);
        var command = new SetupCommand(
            input, TextWriter.Null, new ScriptedHiddenInput("", ""), connections, MemoryApiKeyStore.ForThisSystem(), new SetupDatabase());

        Assert.Equal(0, await command.RunAsync(TestContext.Current.CancellationToken));
        return new HostSettingsFile().Read()!;
    }
}
