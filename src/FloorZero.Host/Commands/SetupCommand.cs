using FloorZero.Data;
using FloorZero.Engine.Accounts;
using MySqlConnector;

namespace FloorZero.Host.Commands;

public sealed class SetupCommand(
    TextReader input, TextWriter output, IHiddenInput hidden, ConnectionStringStore connections, ApiKeyStore apiKeys,
    ISetupDatabase database)
{
    private const string CompanyName = "Floor Zero";

    private readonly Prompter _prompter = new(input, output, hidden);

    public async Task<int> RunAsync(CancellationToken ct)
    {
        var file = new HostSettingsFile();
        var old = file.Read();
        hidden.EnsureAvailable();
        try
        {
            return await SetUpAsync(file, old, ct);
        }
        finally
        {
            // Nothing typed ahead may reach the shell
            hidden.Discard();
        }
    }

    private async Task<int> SetUpAsync(HostSettingsFile file, HostSettings? old, CancellationToken ct)
    {
        if (await AskDatabaseAsync(ct) is not var (connectionString, companies))
        {
            return 1;
        }

        var companyId = CompanyQuestion.Ask(_prompter, companies, old?.CompanyId);
        var answers = SettingsQuestions.Ask(_prompter, old, companyId);
        var apiKey = ApiKeyQuestion.Ask(_prompter, apiKeys);

        var company = await database.EnsureCompanyAsync(connectionString, new Company(companyId, CompanyName), ct);
        var settings = answers with { CompanyId = company.Id };

        // The settings come last, the next setup repairs a stop in between
        var keyReport = "";
        StoreAccess.Write(() =>
        {
            connections.Save(connectionString);
            keyReport = ApiKeyQuestion.Store(apiKeys, apiKey);
            file.Write(settings);
        });
        _prompter.Say($"Gespeichert in {HostSettingsFile.FilePath}");
        _prompter.Say(keyReport);
        ShowLogin(settings.Account);
        return 0;
    }

    private async Task<(string ConnectionString, IReadOnlyList<Company> Companies)?> AskDatabaseAsync(CancellationToken ct)
    {
        var connection = OldConnection();
        while (true)
        {
            ConnectionQuestions.Ask(_prompter, connection);
            try
            {
                if (!await SetUpTablesAsync(connection.ConnectionString, ct))
                {
                    return null;
                }

                return (connection.ConnectionString, await database.ListCompaniesAsync(connection.ConnectionString, ct));
            }
            catch (HostException exception)
            {
                _prompter.Say(exception.Message);
                if (!_prompter.Confirm("Verbindung neu eingeben?", defaultYes: true))
                {
                    return null;
                }
            }
        }
    }

    private async Task<bool> SetUpTablesAsync(string connectionString, CancellationToken ct)
    {
        if ((await database.CheckAsync(connectionString, ct)).IsCurrent)
        {
            return true;
        }

        if (!_prompter.Confirm("Die Datenbank ist noch nicht auf dem Stand. Jetzt einrichten?", defaultYes: false))
        {
            _prompter.Say("Ohne die Tabellen geht nichts. Gespeichert wurde nichts. floorzero setup neu ausführen und mit j antworten.");
            return false;
        }

        await database.ApplyAsync(connectionString, ct);
        _prompter.Say("Die Datenbank ist eingerichtet.");
        return true;
    }

    private MySqlConnectionStringBuilder OldConnection()
    {
        try
        {
            return connections.Read() is { } stored ? ConnectionStringStore.Parse(stored) : ConnectionQuestions.Defaults();
        }
        catch (HostException exception)
        {
            _prompter.Say(exception.Message);
            return ConnectionQuestions.Defaults();
        }
    }

    private void ShowLogin(ClaudeAccount account)
    {
        _prompter.Say($"Jetzt anmelden. {LoginCommand.Where}:");
        _prompter.Say($"Konto {account.Name}");
        _prompter.Say($"  {LoginCommand.For(account.ConfigDirectory)}");
    }
}
