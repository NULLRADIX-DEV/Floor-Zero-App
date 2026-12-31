using Dapper;
using FloorZero.Core.Guarding;
using FloorZero.Data;
using FloorZero.Host.Commands;
using FloorZero.Tests.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Host;

public sealed class ApprovalCommandTests : IAsyncLifetime
{
    private const string Hash = "0000000000000000000000000000000000000000000000000000000000000001";

    private readonly DatabaseFixture _fixture = new();
    private readonly StringWriter _output = new();
    private ApprovalStore _approvals = null!;
    private SessionStore _sessions = null!;
    private Guid _device;
    private Guid _session;
    private bool _running;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => _fixture.InitializeAsync();

    public ValueTask DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task List_shows_the_whole_call()
    {
        var id = await AskAsync("Löschen\nBash: rm -rf build");

        Assert.Equal(0, await Command().ListAsync(Token));

        var text = _output.ToString();
        Assert.Contains(id.ToString(), text);
        Assert.Contains(_session.ToString(), text);
        Assert.Contains("Bash: rm -rf build", text);
    }

    [Fact]
    public async Task Empty_list_says_so()
    {
        await StartAsync();

        Assert.Equal(0, await Command().ListAsync(Token));
        Assert.Contains("Keine offenen Anfragen.", _output.ToString());
    }

    [Fact]
    public async Task Approve_works_only_once()
    {
        var id = await AskAsync("Bash: rm -rf build");

        Assert.Equal(0, await Command().DecideAsync(id.ToString(), granted: true, Token));
        Assert.Contains("Bash: rm -rf build", _output.ToString());
        Assert.Equal(1, await Command().DecideAsync(id.ToString(), granted: true, Token));
        Assert.Equal(1, await Command().DecideAsync(id.ToString(), granted: false, Token));

        Assert.Equal(ApprovalAnswer.Granted, await _approvals.AskAsync(_session, Hash, "x", [], Token));
    }

    [Fact]
    public async Task Refused_call_stays_refused()
    {
        var id = await AskAsync("Bash: rm -rf build");

        Assert.Equal(0, await Command().DecideAsync(id.ToString(), granted: false, Token));

        Assert.Equal(ApprovalAnswer.Refused, await _approvals.AskAsync(_session, Hash, "x", [], Token));
    }

    [Theory]
    [InlineData(true, true, "läuft weiter")]
    [InlineData(false, true, "`floorzero resume`")]
    [InlineData(false, false, "`floorzero resume`")]
    public async Task Decision_says_what_happens_next(bool running, bool granted, string next)
    {
        var id = await AskAsync("Bash: rm -rf build");
        _running = running;

        await Command().DecideAsync(id.ToString(), granted, Token);

        Assert.Contains(next, _output.ToString());
    }

    [Fact]
    public async Task Marks_that_turn_the_text_around_are_shown_as_codes()
    {
        var id = await AskAsync("Bash: rm \u202Etxt.exe\u200B\nweiter");

        await Command().DecideAsync(id.ToString(), granted: false, Token);

        Assert.Contains("rm \\u202Etxt.exe\\u200B\nweiter", _output.ToString());
    }

    [Fact]
    public async Task Decision_for_another_device_says_so()
    {
        var id = await AskAsync("Bash: rm -rf build");
        _sessions = new SessionStore(await _fixture.OpenAsync(Token), (await CompanyAsync()), Guid.NewGuid());

        await Command().DecideAsync(id.ToString(), granted: true, Token);

        Assert.Contains("anderen Gerät", _output.ToString());
        Assert.DoesNotContain("floorzero resume", _output.ToString());
    }

    [Theory]
    [InlineData("nicht-eine-id")]
    [InlineData("00000000-0000-0000-0000-000000000001")]
    public async Task Unknown_id_exits_1(string id)
    {
        await AskAsync("Bash: rm -rf build");

        Assert.Equal(1, await Command().DecideAsync(id, granted: true, Token));
        Assert.Single(await _approvals.ListOpenAsync(Token));
    }

    [Fact]
    public async Task List_names_what_is_allowed_from_then_on()
    {
        await AskAsync("PowerShell: x", new StandingKind("set-content"), new StandingKind("/work/build.ps1", new string('a', 64)));

        await Command().ListAsync(Token);

        var text = _output.ToString().ReplaceLineEndings("\n");
        Assert.Contains(
            "Wenn du zustimmst, darf Claude das künftig immer, ohne zu fragen:\n  Dateien schreiben und überschreiben, auch vorhandene und außerhalb des Arbeitsordners (set-content).\nWenn du zustimmst, darf Claude die Datei build.ps1 künftig immer starten, auch mit anderen Angaben dahinter.\nÄndert sich ihr Inhalt, wirst du wieder gefragt. Startet sie andere Dateien, merkt der Wächter deren Änderungen nicht.\nDas gilt für alle Sitzungen und Projekte. Zurücknehmen: floorzero standing\n",
            text);
        Assert.DoesNotContain("geändert", text);
    }

    [Fact]
    public async Task Changed_file_says_so()
    {
        var id = await AskAsync("first", new StandingKind("/work/build.ps1", new string('a', 64)));
        await _approvals.DecideAsync(id, granted: true, Token);
        await _approvals.AskAsync(_session, Hash, "second", [new StandingKind("/work/build.ps1", new string('b', 64))], Token);

        await Command().ListAsync(Token);

        Assert.Contains("Der Inhalt von build.ps1 hat sich seit deiner letzten Zustimmung geändert.", _output.ToString());
    }

    [Fact]
    public async Task Question_without_kinds_says_that_it_counts_once()
    {
        await AskAsync("Bash: rm -rf build");

        await Command().ListAsync(Token);

        var text = _output.ToString();
        Assert.Equal(2, text.Split("Wenn du zustimmst, läuft das genau einmal. Beim nächsten Mal wirst du wieder gefragt.").Length);
        Assert.Contains("Zustimmen: floorzero approve ", text);
        Assert.DoesNotContain("Sitzungen und Projekte", text);
    }

    [Fact]
    public async Task Approving_kinds_says_how_to_take_it_back()
    {
        var id = await AskAsync("PowerShell: x", new StandingKind("set-content"));

        await Command().DecideAsync(id.ToString(), granted: true, Token);

        var text = _output.ToString();
        Assert.Contains("Zugestimmt, ab jetzt ohne Frage erlaubt. Zurücknehmen: `floorzero standing`.", text);
        Assert.DoesNotContain("nur einmal", text);
    }

    private ApprovalCommand Command() => new(_approvals, _sessions, _output, _ => _running, TimeZoneInfo.Utc);

    private async Task StartAsync()
    {
        var database = await _fixture.OpenAsync(Token);
        var company = await CompanySeed.AddCompanyAsync(database, Token);
        _session = await CompanySeed.AddSessionAsync(database, company, Token);
        _approvals = new ApprovalStore(database, company);
        _device = Assert.Single(await QueryDeviceAsync(database));
        _sessions = new SessionStore(database, company, _device);
    }

    private static async Task<IEnumerable<Guid>> QueryDeviceAsync(Database database)
    {
        await using var connection = await database.OpenAsync(Token);
        return await connection.QueryAsync<Guid>("SELECT device_id FROM sessions");
    }

    private async Task<Guid> CompanyAsync()
    {
        await using var connection = await (await _fixture.OpenAsync(Token)).OpenAsync(Token);
        return await connection.QuerySingleAsync<Guid>("SELECT company_id FROM sessions");
    }

    private async Task<Guid> AskAsync(string summary, params StandingKind[] kinds)
    {
        await StartAsync();
        Assert.Equal(ApprovalAnswer.Open, await _approvals.AskAsync(_session, Hash, summary, kinds, Token));
        return Assert.Single(await _approvals.ListOpenAsync(Token)).Id;
    }
}
