using FloorZero.Core.Sessions;
using FloorZero.Host.Sessions;

namespace FloorZero.Host.Commands;

public sealed class RunCommand(HostContext host)
{
    public async Task<int> RunAsync(RunOptions options, CancellationToken ct)
    {
        await using var driver = new SessionDriver(host);
        var id = Guid.CreateVersion7();
        using var held = SessionLock.TryTake(id);
        // The order is on disk before anything else knows of it
        var file = SessionFile.Open(id);
        var order = file.Add(options.Text);
        SessionScope scope;
        try
        {
            scope = await SessionScope.CreateAsync(
                host, driver.Sessions, id, Path.GetFullPath(options.Repo), options.Text, options.Session, ct);
        }
        catch
        {
            file.Delete();
            throw;
        }

        host.Output.WriteLine($"Sitzung {id} in {scope.WorkFolder}");
        SecretNote.Say(host.Error, options.Text);
        // Sent as written, stored without secrets
        var ending = await driver.RunAsync(scope, file, [new StoredLine(order, options.Text)], continues: false, host.Input, ct);
        if (!file.Exists)
        {
            held?.Discard();
        }

        return SessionEndings.ExitCode(ending);
    }
}
