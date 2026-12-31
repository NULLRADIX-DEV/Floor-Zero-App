using Dapper;
using FloorZero.Core;
using FloorZero.Core.Sessions;
using FloorZero.Data;
using FloorZero.Engine;
using FloorZero.Engine.Claude;
using FloorZero.Host;
using FloorZero.Host.Commands;
using FloorZero.Tests.Data;

namespace FloorZero.Tests.Support;

// A set up device with one repo, and a fake claude that plays one script per process
public sealed class HostWorld : IAsyncDisposable
{
    public const string ClaudeSessionId = "claude-1";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private readonly DatabaseFixture _fixture = new();
    private readonly Queue<string[]> _scripts = new();
    private readonly StringWriter _output = new();
    private readonly List<ClaudeLaunch> _launches = [];
    private FloorZeroHome _home = null!;
    private IsolatedGitConfig _git = null!;
    private TempFolder _folder = null!;
    private FakeClaudeRun _claude = null!;

    public string Repo => Path.Combine(_folder.Path, "repo");

    public HostContext Context { get; set; } = null!;

    public string ConnectionString => _fixture.ConnectionString;

    public string Folder => _folder.Path;

    public FakeEventWriter Events { get; } = new();

    public Func<ClaudeLaunch, Task>? OnStart { get; set; }

    public IReadOnlyList<ClaudeLaunch> Launches
    {
        get
        {
            lock (_launches)
            {
                return [.. _launches];
            }
        }
    }

    public string Output
    {
        get
        {
            lock (_output)
            {
                return _output.ToString();
            }
        }
    }

    public string LogPath => _claude.LogPath;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Without a database only what stops before the first row can be tested
    public static async Task<HostWorld> CreateAsync(bool database = true)
    {
        var world = new HostWorld();
        await world._fixture.InitializeAsync();
        var store = database ? await world._fixture.OpenAsync(Token) : new Database("Server=127.0.0.1;Port=1;Database=none;Connection Timeout=1");
        await world.StartAsync(store, database);
        return world;
    }

    public HostWorld Script(params string[] lines)
    {
        _scripts.Enqueue(lines);
        return this;
    }

    public void Change(Func<HostSettings, HostSettings> change) => Context = Context with { Settings = change(Context.Settings) };

    public Task<int> RunAsync(string text = "Arbeite", CancellationToken? ct = null) =>
        new RunCommand(Context).RunAsync(new RunOptions(Repo, text, new ModelOptions("haiku", 0.5m)), ct ?? Token);

    public Task<int> ResumeAsync() => new ResumeCommand(Context).RunAsync(new ModelOptions("haiku"), Token);

    public SessionStore Sessions(Guid? device = null) =>
        new(Context.Database, Context.Settings.CompanyId, device ?? Context.Settings.DeviceId);

    public ApprovalStore Approvals => new(Context.Database, Context.Settings.CompanyId);

    // A session of an earlier run, with its worktree and the transcript of claude
    public async Task<Guid> SeedSessionAsync(
        SessionState state = SessionState.Running, string? holdReason = null, IReadOnlyList<string>? pending = null, Guid? device = null)
    {
        var id = Guid.CreateVersion7();
        var tree = await new WorktreeManager(FloorZeroPaths.Worktrees, Context.Settings.Committer)
            .CreateAsync(Repo, $"floorzero/{id.ToString("N")[^8..]}", "refs/heads/main", Token);
        var sessions = Sessions(device);
        Assert.True(await sessions.CreateAsync(id, "desk", "haiku", null, pending ?? [], Token));
        await sessions.SetWorkFolderAsync(id, tree.Path, Token);
        await sessions.SetClaudeSessionAsync(id, ClaudeSessionId, Token);
        if (state != SessionState.Running)
        {
            await sessions.EndAsync(id, state, holdReason, null, Token);
        }

        Transcripts.Write(Context.Settings.Account, ClaudeSessionId);
        return id;
    }

    public async Task<(string State, string? HoldReason, string? Pending, string WorkFolder)> SessionAsync(Guid? id = null)
    {
        await using var connection = await Context.Database.OpenAsync(Token);
        return await connection.QuerySingleAsync<(string, string?, string?, string)>(
            "SELECT state, hold_reason, pending_messages, work_folder FROM sessions WHERE @id IS NULL OR id = @id", new { id });
    }

    public static string Hex(Guid id) => $"UNHEX('{Convert.ToHexString(id.ToByteArray(bigEndian: true))}')";

    public async Task<Guid> OnlySessionAsync() => Assert.Single(await QueryAsync<Guid>("SELECT id FROM sessions"));

    public async Task<IReadOnlyList<T>> QueryAsync<T>(string sql)
    {
        await using var connection = await Context.Database.OpenAsync(Token);
        return (await connection.QueryAsync<T>(sql)).ToList();
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var connection = await Context.Database.OpenAsync(Token);
        await connection.ExecuteAsync(sql);
    }

    public IReadOnlyList<string> Inputs() =>
    [
        .. FakeClaudeLog.Read(LogPath).Where(entry => entry.HasKind("input"))
            .Select(entry => FakeClaudeInput.Text(entry.GetProperty("line").GetString()!))
            .OfType<string>(),
    ];

    public Task WaitForLogAsync(string kind, int count = 1) =>
        FakeClaudeLog.WaitForAsync(LogPath, log => log.Count(entry => entry.HasKind(kind)) >= count, Token, Patience);

    // A whole session starts first, on a busy machine that takes a while
    public static Task WaitUntilAsync(Func<bool> condition) =>
        Wait.UntilAsync(() => Task.FromResult(condition()), TimeSpan.FromMilliseconds(20), Patience);

    public async ValueTask DisposeAsync()
    {
        if (_claude is not null)
        {
            await _claude.DisposeAsync();
            _folder.Dispose();
            _git.Dispose();
            _home.Dispose();
        }

        await _fixture.DisposeAsync();
    }

    private async Task StartAsync(Database database, bool migrated)
    {
        _home = new FloorZeroHome();
        _git = new IsolatedGitConfig();
        _folder = new TempFolder();
        _claude = new FakeClaudeRun();
        await TestRepo.CreateAsync(_folder.Path);
        var sample = SettingsSamples.Create();
        var settings = sample with
        {
            Released = [Repo],
            Account = sample.Account with { ConfigDirectory = Path.Combine(_folder.Path, "account") },
        };
        var output = TextWriter.Synchronized(_output);
        Context = new HostContext(settings, database, FakeClaude.Path, GuardProgram.Path, PowerShellProgram.Path)
        {
            Start = StartClaudeAsync,
            ApiKeys = new FixedKeyStore(null),
            ApprovalPoll = TimeSpan.FromMilliseconds(100),
            Output = output,
            Error = output,
        };
        if (migrated)
        {
            await new CompanyStore(database).EnsureAsync(new Company(settings.CompanyId, "Test"), Token);
        }
        else
        {
            Context = Context with { Events = Events };
        }
    }

    private async Task<ClaudeSession> StartClaudeAsync(ClaudeLaunch launch, CancellationToken ct)
    {
        lock (_launches)
        {
            _launches.Add(launch);
        }

        if (OnStart is not null)
        {
            await OnStart(launch);
        }

        _claude.WriteScript(_scripts.Dequeue());
        var environment = new Dictionary<string, string>(launch.Environment)
        {
            ["FAKE_CLAUDE_LOG"] = _claude.LogPath,
            ["FAKE_CLAUDE_SCRIPT"] = _claude.ScriptPath,
        };
        return await ClaudeSession.StartAsync(launch with { Environment = environment }, ct);
    }
}
