using System.Diagnostics;
using System.Text;
using FloorZero.Core;
using FloorZero.Data;
using FloorZero.Engine.Accounts;
using FloorZero.Host;
using FloorZero.Host.Commands;
using FloorZero.Tests.Support;
using MySqlConnector;

namespace FloorZero.Tests.Host;

[Collection(typeof(EnvironmentCollection))]
public sealed class SetupCommandTests : IDisposable
{
    private const string Password = "invented-secret-4711";
    private const string ApiKey = "invented-api-key-0815";

    private readonly FloorZeroHome _home = new();
    private readonly TempFolder _folder = new();
    private readonly ConnectionStringStore _connections = MemoryConnectionStringStore.ForThisSystem();
    private readonly ApiKeyStore _apiKeys = MemoryApiKeyStore.ForThisSystem();
    private readonly FakeSetupDatabase _database = new();
    private readonly StringWriter _output = new();

    private string Projects => Path.Combine(_folder.Path, "projects");

    private string AccountFolder => Path.Combine(_folder.Path, "account");

    private static string[] Connection => ["db.example.org", "", "", ""];

    private string[] Values => SetupAnswers.Values(Projects);

    private string[] FirstAnswers => [.. Connection, .. Values, .. SetupAnswers.Account(AccountFolder)];

    // Connection, values and the account
    private static string[] KeepAll => [.. Enumerable.Repeat("", 4 + 10 + 2)];

    public void Dispose()
    {
        _folder.Dispose();
        _home.Dispose();
    }

    [Fact]
    public async Task Setup_writes_settings_and_keeps_secrets_out()
    {
        Assert.Equal(0, await RunAsync(FirstAnswers, Password, ApiKey));

        var settings = new HostSettingsFile().Read()!;
        Assert.Equal("Ada Example", settings.Committer.Name);
        Assert.Equal("ada@example.org", settings.Committer.Email);
        Assert.Equal("desk", settings.DeviceName);
        Assert.Equal(["acme", "example-org"], settings.AllowedOwners);
        Assert.Equal([Projects], settings.ProjectFolders);
        Assert.Equal(["example.org/acme/tool"], settings.Released);
        Assert.Equal(["blocked.example.org"], settings.Blocked);
        Assert.Equal(["blocked"], settings.BlockedServers);
        Assert.Equal(["cliphub", "filmhub"], settings.PublishServers);
        Assert.Equal(["cliphub", "clip-kit"], settings.PublishPrograms);
        var account = settings.Account;
        Assert.Equal(("main", AccountFolder), (account.Name, account.ConfigDirectory));
        Assert.All([account.Id, settings.DeviceId, settings.CompanyId], id => Assert.NotEqual(Guid.Empty, id));

        var stored = ConnectionStringStore.Parse(_connections.Read()!);
        Assert.Equal(("db.example.org", 3306u, "floorzero", "floorzero", Password),
            (stored.Server, stored.Port, stored.Database, stored.UserID, stored.Password));
        Assert.Equal([_connections.Read()!], _database.Checked);
        Assert.All(Directory.EnumerateFiles(_home.Path, "*", SearchOption.AllDirectories), file =>
        {
            var bytes = File.ReadAllBytes(file);
            Assert.All([Password, ApiKey], secret =>
            {
                Assert.DoesNotContain(secret, Encoding.UTF8.GetString(bytes));
                Assert.DoesNotContain(secret, Encoding.Unicode.GetString(bytes));
            });
        });
    }

    [Fact]
    public async Task Second_setup_offers_the_old_values()
    {
        await RunAsync(FirstAnswers, Password);
        var first = new HostSettingsFile().Read()!;
        var connection = _connections.Read();
        _output.GetStringBuilder().Clear();

        Assert.Equal(0, await RunAsync(KeepAll, ""));

        Assert.Equivalent(first, new HostSettingsFile().Read(), strict: true);
        Assert.Equal(connection, _connections.Read());
        var shown = _output.ToString();
        Assert.All(
            ["[db.example.org]", "[3306]", "[Ada Example]", "[ada@example.org]", "[desk]", "[acme; example-org]", $"[{Projects}]", "[main]", $"[{AccountFolder}]"],
            value => Assert.Contains(value, shown));
    }

    [Fact]
    public async Task Password_shows_only_set()
    {
        await RunAsync(FirstAnswers, Password);
        Assert.DoesNotContain("[gesetzt]", _output.ToString());
        _output.GetStringBuilder().Clear();

        await RunAsync(KeepAll, "");

        Assert.Contains("Passwort [gesetzt]:", _output.ToString());
    }

    [Fact]
    public async Task Password_appears_in_no_output()
    {
        await RunAsync(FirstAnswers, Password, ApiKey);
        await RunAsync(KeepAll, "");
        var command = Command(["", "", "", "", "n"], new ScriptedHiddenInput(""), new SetupDatabase());
        _connections.Save($"Server=127.0.0.1;Port=1;Database=floor;User ID=floor;Password={Password};Connection Timeout=2");

        Assert.Equal(1, await command.RunAsync(TestContext.Current.CancellationToken));

        Assert.DoesNotContain(Password, _output.ToString());
        Assert.DoesNotContain(ApiKey, _output.ToString());
    }

    [Fact]
    public async Task Api_key_is_stored_and_its_use_is_said()
    {
        await RunAsync(FirstAnswers, Password, ApiKey);

        Assert.Equal(ApiKey, _apiKeys.Read());
        Assert.Contains("höchstens 5 Dollar", _output.ToString());
    }

    [Fact]
    public async Task No_api_key_stays_none()
    {
        await RunAsync(FirstAnswers, Password, "");

        Assert.Null(_apiKeys.Read());
        Assert.DoesNotContain("API-Schlüssel [gesetzt]", _output.ToString());
        Assert.Contains("Kein API-Schlüssel gespeichert.", _output.ToString());
        Assert.DoesNotContain("behalten", _output.ToString());
    }

    [Fact]
    public async Task Empty_api_key_keeps_the_old_one_and_shows_only_set()
    {
        await RunAsync(FirstAnswers, Password, ApiKey);
        _output.GetStringBuilder().Clear();

        await RunAsync(KeepAll, "", "");

        Assert.Equal(ApiKey, _apiKeys.Read());
        Assert.Contains("API-Schlüssel [gesetzt]:", _output.ToString());
        Assert.DoesNotContain(ApiKey, _output.ToString());
    }

    [Fact]
    public async Task Minus_removes_the_api_key()
    {
        await RunAsync(FirstAnswers, Password, ApiKey);

        await RunAsync(KeepAll, "", "-");

        Assert.Null(_apiKeys.Read());
    }

    [Fact]
    public async Task Unreadable_api_key_is_said_and_setup_goes_on()
    {
        var command = new SetupCommand(
            SetupAnswers.Lines(FirstAnswers), _output, new ScriptedHiddenInput(Password, ""), _connections, new ThrowingKeyStore(), _database);

        Assert.Equal(0, await command.RunAsync(TestContext.Current.CancellationToken));

        Assert.Contains("API-Schlüssel ist nicht lesbar", _output.ToString());
        Assert.DoesNotContain("The data is invalid", _output.ToString());
    }

    [Fact]
    public async Task One_company_of_the_database_is_taken()
    {
        var company = new Company(Guid.CreateVersion7(), "Acme");
        _database.Companies.Add(company);

        await RunAsync(FirstAnswers, Password);

        Assert.Equal(company.Id, new HostSettingsFile().Read()!.CompanyId);
        Assert.Equal([company], _database.Companies);
    }

    [Fact]
    public async Task Without_a_company_setup_adds_one_only_once()
    {
        await RunAsync(FirstAnswers, Password);
        await RunAsync(KeepAll, "");

        Assert.Equal(new HostSettingsFile().Read()!.CompanyId, Assert.Single(_database.Companies).Id);
    }

    [Fact]
    public async Task Several_companies_are_shown_and_asked()
    {
        var other = new Company(Guid.CreateVersion7(), "Other");
        _database.Companies.AddRange([new Company(Guid.CreateVersion7(), "Acme"), other]);

        await RunAsync([.. Connection, "3", "2", .. Values, .. SetupAnswers.Account(AccountFolder)], Password);
        Assert.Equal(other.Id, new HostSettingsFile().Read()!.CompanyId);
        Assert.Contains("1) Acme", _output.ToString());
        Assert.Contains("2) Other", _output.ToString());

        await RunAsync(["", "", "", "", "", .. Enumerable.Repeat("", 10 + 2)], "");
        Assert.Equal(other.Id, new HostSettingsFile().Read()!.CompanyId);
        Assert.Equal(2, _database.Companies.Count);
    }

    [Fact]
    public async Task Company_that_appears_during_the_questions_is_the_one_in_the_settings()
    {
        var other = new Company(Guid.CreateVersion7(), "Acme");
        _database.AddedMeanwhile = other;

        Assert.Equal(0, await RunAsync(FirstAnswers, Password));

        Assert.Equal(other.Id, new HostSettingsFile().Read()!.CompanyId);
        Assert.Equal([other], _database.Companies);
    }

    [Fact]
    public async Task Declined_migration_stops_and_saves_nothing()
    {
        _database.State = new(0, 1);

        Assert.Equal(1, await RunAsync([.. Connection, "n"], Password));

        Assert.Contains("Ohne die Tabellen", _output.ToString());
        Assert.Empty(Directory.EnumerateFileSystemEntries(_home.Path));
        Assert.Null(_connections.Read());
        Assert.Empty(_database.Applied);
        Assert.Empty(_database.Companies);
    }

    [Theory]
    [InlineData("https://ada:invented-token@example.org/acme/tool")]
    [InlineData("invented-token@example.org:acme/tool")]
    [InlineData("https://ada ada:invented-token@example.org/acme/tool")]
    [InlineData("//ada:invented-token@example.org/acme/tool")]
    public async Task Address_with_user_info_is_refused_and_shown_nowhere(string address)
    {
        string[] values = ["Ada Example", "ada@example.org", "desk", address, "acme", address, Projects,
            address, "example.org/acme/tool", address, "blocked.example.org", "", "", ""];

        Assert.Equal(0, await RunAsync([.. Connection, .. values, .. SetupAnswers.Account(AccountFolder)], Password));

        Assert.Contains("ohne Benutzer und Passwort", _output.ToString());
        Assert.DoesNotContain("invented-token", _output.ToString());
        Assert.DoesNotContain("invented-token", File.ReadAllText(HostSettingsFile.FilePath));
    }

    [Fact]
    public async Task Stored_address_with_user_info_is_not_shown_and_not_kept()
    {
        await RunAsync(FirstAnswers, Password);
        var file = new HostSettingsFile();
        file.Write(file.Read()! with { Blocked = ["https://ada:invented-token@example.org/acme/tool"] });
        _output.GetStringBuilder().Clear();

        await RunAsync([.. Enumerable.Repeat("", 4 + 6), "", "blocked.example.org", "", "", "", "", ""], "");

        Assert.DoesNotContain("invented-token", _output.ToString());
        Assert.Equal(["blocked.example.org"], file.Read()!.Blocked);
    }

    [Fact]
    public async Task Host_with_a_port_can_be_blocked_but_not_released()
    {
        string[] values = ["Ada Example", "ada@example.org", "desk", "acme", Projects, "blocked:8443/app", "", "blocked:8443/app", "", "", ""];

        await RunAsync([.. Connection, .. values, .. SetupAnswers.Account(AccountFolder)], Password);

        var settings = new HostSettingsFile().Read()!;
        Assert.Empty(settings.Released);
        Assert.Equal(["blocked:8443/app"], settings.Blocked);
    }

    [Fact]
    public async Task Further_pasted_lines_are_thrown_away_and_the_question_is_asked_again()
    {
        var hidden = new ScriptedHiddenInput("half", Password, "") { Pastes = 1 };

        Assert.Equal(0, await Command(FirstAnswers, hidden, _database).RunAsync(TestContext.Current.CancellationToken));

        Assert.Contains("nur eine Zeile", _output.ToString());
        Assert.Equal(Password, ConnectionStringStore.Parse(_connections.Read()!).Password);
        Assert.Equal(hidden.Reads + 1, hidden.Discards);
    }

    [Fact]
    public async Task Input_is_thrown_away_when_setup_fails_too()
    {
        var hidden = new ScriptedHiddenInput(Password);

        await Assert.ThrowsAsync<HostException>(
            () => Command([.. Connection, "Ada Example"], hidden, _database).RunAsync(TestContext.Current.CancellationToken));

        Assert.Equal(hidden.Reads + 1, hidden.Discards);
    }

    [Fact]
    public async Task Failing_save_of_the_connection_leaves_the_settings_unwritten()
    {
        var command = new SetupCommand(SetupAnswers.Lines(FirstAnswers), _output, new ScriptedHiddenInput(Password, ""),
            new ThrowingConnectionStore(), _apiKeys, _database);

        var error = await Assert.ThrowsAsync<HostException>(() => command.RunAsync(TestContext.Current.CancellationToken));

        Assert.Contains("Speichern in", error.Message);
        Assert.Contains("floorzero setup", error.Message);
        Assert.Contains("schon gespeichert", error.Message);
        Assert.False(File.Exists(HostSettingsFile.FilePath));
    }

    [Fact]
    public async Task Settings_that_cannot_be_written_are_reported_after_the_secrets()
    {
        Directory.CreateDirectory(HostSettingsFile.FilePath);

        var error = await Assert.ThrowsAsync<HostException>(() => RunAsync(FirstAnswers, Password, ApiKey));

        Assert.Contains("Speichern in", error.Message);
        Assert.NotNull(_connections.Read());
        Assert.Equal(ApiKey, _apiKeys.Read());
    }

    [Fact]
    public async Task Unreadable_stored_connection_is_said_and_asked_again()
    {
        var command = new SetupCommand(SetupAnswers.Lines(FirstAnswers), _output, new ScriptedHiddenInput(Password, ""),
            new UnreadableConnectionStore(), _apiKeys, _database);

        Assert.Equal(0, await command.RunAsync(TestContext.Current.CancellationToken));

        Assert.Contains("neu eingeben", _output.ToString());
    }

    [Theory]
    [InlineData("", "behalten")]
    [InlineData("-", "entfernt")]
    [InlineData("invented-other-key", "gespeichert")]
    public async Task What_happened_to_the_api_key_is_said(string answer, string expected)
    {
        await RunAsync(FirstAnswers, Password, ApiKey);
        _output.GetStringBuilder().Clear();

        await RunAsync(KeepAll, "", answer);

        Assert.Contains($"API-Schlüssel {expected}.", _output.ToString());
        Assert.DoesNotContain("invented", _output.ToString());
    }

    [Theory]
    [InlineData("other.example.org", "")]
    [InlineData("", "other")]
    public async Task Old_password_does_not_go_to_another_server_or_user(string server, string user)
    {
        await RunAsync(FirstAnswers, Password);

        await RunAsync([server, "", "", user, .. Enumerable.Repeat("", 10 + 2)], "");

        Assert.Equal("", ConnectionStringStore.Parse(_connections.Read()!).Password);
    }

    [Fact]
    public async Task Second_setup_keeps_what_it_does_not_ask_for()
    {
        await RunAsync(FirstAnswers, Password);
        var file = new HostSettingsFile();
        var settings = file.Read()!;
        file.Write(settings with { Account = settings.Account with { MaxParallel = 3 } });
        _connections.Save(_connections.Read() + ";SslMode=Required");

        await RunAsync(KeepAll, "");

        Assert.Equal(3, file.Read()!.Account.MaxParallel);
        Assert.Equal(MySqlSslMode.Required, ConnectionStringStore.Parse(_connections.Read()!).SslMode);
    }

    [Fact]
    public async Task Folder_of_the_account_is_kept_without_a_separator_at_its_end()
    {
        await RunAsync([.. Connection, .. Values, .. SetupAnswers.Account(AccountFolder + Path.DirectorySeparatorChar)], Password);

        Assert.Equal(AccountFolder, new HostSettingsFile().Read()!.Account.ConfigDirectory);
    }

    [Fact]
    public async Task Login_command_stands_on_its_own_line_and_quotes_every_quote()
    {
        var folder = Path.Combine(_folder.Path, "a'b\u2019c");

        await RunAsync([.. Connection, .. Values, .. SetupAnswers.Account(folder)], Password);

        var quoted = OperatingSystem.IsWindows() ? folder.Replace("'", "''").Replace("\u2019", "\u2019\u2019") : folder.Replace("'", "'\\''");
        var line = Assert.Single(_output.ToString().Split('\n'), line => line.Contains("claude auth login"));
        Assert.Contains($"'{quoted}'", line);
        Assert.DoesNotContain("main:", line);
        Assert.Contains(OperatingSystem.IsWindows() ? "In PowerShell ausführen" : "In der Shell ausführen", _output.ToString());
    }

    [Fact]
    public async Task Wrong_connection_is_reported_without_details()
    {
        _database.FailingChecks = 1;

        var exit = await RunAsync(
            [.. Connection, "j", "", "", "", "", .. Values, .. SetupAnswers.Account(AccountFolder)], Password, "");

        Assert.Equal(0, exit);
        Assert.Contains("ungültig", _output.ToString());
        Assert.Equal(2, _database.Checked.Count);
        Assert.Equal(_database.Checked[0], _database.Checked[1]);
    }

    [Fact]
    public async Task Giving_up_on_a_wrong_connection_writes_nothing()
    {
        _database.FailingChecks = 1;

        Assert.Equal(1, await RunAsync([.. Connection, "n"], Password));

        Assert.Empty(Directory.EnumerateFileSystemEntries(_home.Path));
        Assert.Null(_connections.Read());
    }

    [Fact]
    public async Task Broken_settings_file_is_not_replaced()
    {
        File.WriteAllText(HostSettingsFile.FilePath, "{ broken");

        var error = await Assert.ThrowsAsync<HostException>(() => RunAsync(FirstAnswers, Password));

        Assert.Contains("nicht lesbar", error.Message);
        Assert.Equal("{ broken", File.ReadAllText(HostSettingsFile.FilePath));
        Assert.Null(_connections.Read());
        Assert.Empty(_database.Checked);
    }

    [Fact]
    public async Task Without_a_console_nothing_is_written()
    {
        var command = Command(FirstAnswers, new ConsoleHiddenInput(inputRedirected: true, () => default, () => false), _database);

        await Assert.ThrowsAsync<HostException>(() => command.RunAsync(TestContext.Current.CancellationToken));

        Assert.Empty(Directory.EnumerateFileSystemEntries(_home.Path));
        Assert.Empty(_database.Checked);
        Assert.Equal("", _output.ToString());
    }

    [Fact]
    public async Task End_of_input_stops_and_writes_nothing()
    {
        var error = await Assert.ThrowsAsync<HostException>(() => RunAsync([.. Connection, "Ada Example"], Password));

        Assert.Contains("abgebrochen", error.Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_home.Path));
    }

    [Fact]
    public async Task Migrations_run_only_after_a_yes()
    {
        _database.State = new(0, 1);

        Assert.Equal(0, await RunAsync([.. Connection, "j", .. Values, .. SetupAnswers.Account(AccountFolder)], Password));

        Assert.Equal([_connections.Read()!], _database.Applied);
        Assert.Single(_database.Companies);
    }

    [Fact]
    public async Task Unusable_answers_are_asked_again()
    {
        string[] answers =
        [
            "", "db.example.org", "port", "", "", "",
            "", "Ada Example", "ada", "ada@example.org", "desk", "not an owner", "acme", "relative", Projects,
            "nonsense", "", "nonsense", "blocked.example.org", "", "", "",
            "", "-", "main", "relative", AccountFolder,
        ];

        Assert.Equal(0, await RunAsync(answers, Password));

        var settings = new HostSettingsFile().Read()!;
        Assert.Equal(["acme"], settings.AllowedOwners);
        Assert.Equal([Projects], settings.ProjectFolders);
        Assert.Empty(settings.Released);
        Assert.Equal(["blocked.example.org"], settings.Blocked);
        Assert.Equal("main", settings.Account.Name);
    }

    [Fact]
    public async Task Minus_empties_a_list()
    {
        await RunAsync(FirstAnswers, Password);

        await RunAsync([.. Connection.Select(_ => ""), "", "", "", "-", "-", "-", "-", "-", "-", "-", "", ""], "");

        var settings = new HostSettingsFile().Read()!;
        Assert.Empty(settings.AllowedOwners);
        Assert.Empty(settings.ProjectFolders);
        Assert.Empty(settings.Released);
        Assert.Empty(settings.Blocked);
        Assert.Empty(settings.BlockedServers!);
        Assert.Empty(settings.PublishServers!);
        Assert.Empty(settings.PublishPrograms!);
    }

    [Fact]
    public async Task New_account_gets_a_folder_under_home_by_default()
    {
        await RunAsync([.. Connection, .. Values, "main", ""], Password);

        var account = new HostSettingsFile().Read()!.Account;
        Assert.Equal(Path.Combine(FloorZeroPaths.Accounts, "main"), account.ConfigDirectory);
    }

    [Fact]
    public async Task Setup_prints_the_login_command_and_starts_nothing()
    {
        var tools = Directory.CreateDirectory(Path.Combine(_folder.Path, "tools")).FullName;
        var claude = FakeClaude.CopyAs(tools, "claude");
        var log = Path.Combine(_folder.Path, "claude.log");
        var path = Environment.GetEnvironmentVariable("PATH");
        Environment.SetEnvironmentVariable("PATH", tools + Path.PathSeparator + path);
        Environment.SetEnvironmentVariable("FAKE_CLAUDE_LOG", log);
        try
        {
            await RunAsync(FirstAnswers, Password);

            var shown = _output.ToString();
            Assert.Contains("claude auth login", shown);
            Assert.Contains($"'{AccountFolder}'", shown);
            Assert.False(File.Exists(log));

            // The trap works: a started claude would have written the log
            using var process = Process.Start(claude);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            Assert.True(File.Exists(log));
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", path);
            Environment.SetEnvironmentVariable("FAKE_CLAUDE_LOG", null);
        }
    }

    // The trailing empty value keeps the API key
    private Task<int> RunAsync(string[] answers, params string[] hidden) =>
        Command(answers, new ScriptedHiddenInput([.. hidden, ""]), _database).RunAsync(TestContext.Current.CancellationToken);

    private SetupCommand Command(string[] answers, IHiddenInput hidden, ISetupDatabase database) =>
        new(SetupAnswers.Lines(answers), _output, hidden, _connections, _apiKeys, database);
}
