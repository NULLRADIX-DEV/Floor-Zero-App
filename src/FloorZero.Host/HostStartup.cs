using FloorZero.Data;

namespace FloorZero.Host;

public sealed record OpenedHost(HostSettings Settings, Database Database);

// Everything a command needs is checked before anything is created
public sealed class HostStartup(ConnectionStringStore connections, ISetupDatabase setup)
{
    private const string RunSetup = "Bitte einmal `floorzero setup` ausführen.";

    public async Task<OpenedHost> OpenAsync(CancellationToken ct)
    {
        var settings = new HostSettingsFile().Read() ?? throw new HostException(RunSetup);
        if (settings.BlockedServers is null || settings.PublishServers is null || settings.PublishPrograms is null)
        {
            throw new HostException($"Gesperrte Server und Plattformen sind noch nicht bestätigt. {RunSetup}");
        }

        var connectionString = connections.Read() ?? throw new HostException(RunSetup);
        var schema = await setup.CheckAsync(connectionString, ct);
        // Only setup migrates
        return schema.IsCurrent ? new OpenedHost(settings, new Database(connectionString)) : throw new HostException(RunSetup);
    }
}
