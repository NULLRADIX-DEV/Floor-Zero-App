using System.ComponentModel;
using System.Diagnostics;
using FloorZero.Data;
using FloorZero.Engine.Accounts;
using FloorZero.Host;
using FloorZero.Host.Commands;
using FloorZero.Host.Sessions;

using var stop = new CancellationTokenSource();
try
{
    switch (args)
    {
        case ["setup"]:
            var setup = new SetupCommand(
                Console.In, Console.Out, new ConsoleHiddenInput(), new ConnectionStringStore(), new ApiKeyStore(),
                new SetupDatabase());
            return await setup.RunAsync(stop.Token);
        case ["app", .. var rest]:
            return await new AppCommand(Startup(), Console.In, Console.Out, OpenBrowser).RunAsync(rest, stop.Token);
        case ["run", .. var rest] when RunOptions.From(rest) is { } run:
            return await new RunCommand(await SessionHostAsync()).RunAsync(run, stop.Token);
        case ["resume", .. var rest]
            when CommandOptions.Parse(rest, ModelOptions.ModelName, ModelOptions.BudgetName) is { } values
            && ModelOptions.From(values) is { } options:
            return await new ResumeCommand(await SessionHostAsync()).RunAsync(options, stop.Token);
        case ["approvals"]:
            return await (await ApprovalsAsync()).ListAsync(stop.Token);
        case ["approve", var id]:
            return await (await ApprovalsAsync()).DecideAsync(id, granted: true, stop.Token);
        case ["refuse", var id]:
            return await (await ApprovalsAsync()).DecideAsync(id, granted: false, stop.Token);
        case ["release", var id]:
            var own = await OpenAsync();
            var held = new SessionStore(own.Database, own.Settings.CompanyId, own.Settings.DeviceId);
            return await new ReleaseCommand(held, Console.Out).RunAsync(id, stop.Token);
        case ["standing", .. var rest]:
            var opened = await OpenAsync();
            var standing = new StandingApprovals(opened.Database, opened.Settings.CompanyId);
            return await new StandingCommand(standing, Console.Out).RunAsync(rest, stop.Token);
        default:
            Console.Error.WriteLine($"""
                Befehle:
                  floorzero setup                 Datenbank, Commits, Repos und Konto einrichten
                  {AppCommand.Usage}   die Oberfläche öffnen
                  floorzero run --repo <pfad> --text <auftrag> [--model <name>] [--max-budget-usd <betrag>]
                  floorzero resume [--model <name>] [--max-budget-usd <betrag>]
                  floorzero approvals             offene Anfragen zeigen
                  floorzero approve <id>          einen Aufruf erlauben
                  floorzero refuse <id>           einen Aufruf ablehnen
                  floorzero release <id>          eine festgehaltene Sitzung freigeben
                  floorzero standing [revoke <id>]  dauerhafte Erlaubnisse
                """);
            return 1;
    }
}
catch (OperationCanceledException) when (stop.IsCancellationRequested)
{
    Console.Error.WriteLine("Abgebrochen, bevor eine Sitzung lief.");
    return 1;
}
catch (Exception exception)
{
    Console.Error.WriteLine(Failure.Describe(exception));
    return 1;
}

HostStartup Startup() => new(new ConnectionStringStore(), new SetupDatabase());

Task<OpenedHost> OpenAsync() => Startup().OpenAsync(stop.Token);

async Task<ApprovalCommand> ApprovalsAsync()
{
    var opened = await OpenAsync();
    var approvals = new ApprovalStore(opened.Database, opened.Settings.CompanyId);
    var sessions = new SessionStore(opened.Database, opened.Settings.CompanyId, opened.Settings.DeviceId);
    return new ApprovalCommand(approvals, sessions, Console.Out, SessionLock.IsHeld);
}

// Sessions run claude and the guard, both are looked for before anything is created
async Task<HostContext> SessionHostAsync()
{
    var opened = await OpenAsync();
    var claude = ClaudeProgram.Find();
    var guard = GuardProgramFile.Find();
    Console.CancelKeyPress += (_, pressed) =>
    {
        // A second press ends the process at once
        pressed.Cancel = !stop.IsCancellationRequested;
        stop.Cancel();
    };
    return new HostContext(opened.Settings, opened.Database, claude, guard, GuardProgramFile.FindReader())
    {
        VersionWarning = await ClaudeProgram.VersionAsync(claude, stop.Token),
        Input = Console.In,
        Output = TextWriter.Synchronized(Console.Out),
        Error = TextWriter.Synchronized(Console.Error),
    };
}

static void OpenBrowser(string link)
{
    try
    {
        using var browser = Process.Start(new ProcessStartInfo(link) { UseShellExecute = true });
    }
    catch (Win32Exception)
    {
        throw new HostException("Der Browser ließ sich nicht öffnen. Bitte mit --no-browser starten und den Link selbst öffnen.");
    }
}
