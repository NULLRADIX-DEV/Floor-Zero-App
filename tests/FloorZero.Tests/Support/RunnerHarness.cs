using FloorZero.Core.Events;
using FloorZero.Engine.Accounts;
using FloorZero.Engine.Claude;

namespace FloorZero.Tests.Support;

public sealed class RunnerHarness : IAsyncDisposable
{
    private readonly Queue<string[]> _scripts = new();
    private readonly List<ClaudeEvent> _events = [];

    public RunnerHarness(
        string? apiKey = null, StuckLimits? limits = null, int? maxParallel = null, ApiKeyStore? store = null, TimeProvider? time = null, RunnerHarness? sharing = null)
    {
        Account = sharing?.Account ?? new SignedInAccount(
            new ClaudeAccount(Guid.NewGuid(), "Konto 1", Path.Combine(Run.Folder, "account"), maxParallel), time ?? TimeProvider.System);
        Runner = new SessionRunner(
            Account, StartAsync, store ?? new FixedKeyStore(apiKey), time ?? TimeProvider.System, limits ?? new StuckLimits(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(5)));
    }

    public FakeClaudeRun Run { get; } = new();

    public SignedInAccount Account { get; }

    public SessionRunner Runner { get; }

    public List<ClaudeLaunch> Launches { get; } = [];

    public List<DateTimeOffset> LaunchTimes { get; } = [];

    public DateTimeOffset? FirstLimitAt { get; private set; }

    // A copy, the run goes on adding
    public IReadOnlyList<ClaudeEvent> Events
    {
        get
        {
            lock (_events)
            {
                return [.. _events];
            }
        }
    }

    public Func<int, Task>? BeforeStart { get; set; }

    public ValueTask DisposeAsync() => Run.DisposeAsync();

    public RunnerHarness Script(params string[] lines)
    {
        _scripts.Enqueue(lines);
        return this;
    }

    public Task<RunResult> RunAsync(string message = "Arbeite", CancellationToken? ct = null, ClaudeLaunch? template = null) =>
        Runner.RunAsync(template ?? Run.Launch(), message, Record, ct ?? TestContext.Current.CancellationToken);

    public string WriteTranscript(string sessionId) => Transcripts.Write(Account.Account, sessionId);

    public async Task<IReadOnlyList<IReadOnlyList<string>>> MessagesPerProcessAsync(int processes)
    {
        var log = await FakeClaudeLog.WaitForAsync(Run.LogPath, entries => entries.Count(entry => entry.HasKind("start")) >= processes, TestContext.Current.CancellationToken);
        var perProcess = new List<List<string>>();
        foreach (var entry in log)
        {
            if (entry.HasKind("start"))
            {
                perProcess.Add([]);
            }
            else if (entry.HasKind("input") && FakeClaudeInput.Text(entry.GetProperty("line").GetString()!) is { } text)
            {
                perProcess[^1].Add(text);
            }
        }

        return perProcess;
    }

    private void Record(ClaudeEvent claudeEvent)
    {
        lock (_events)
        {
            _events.Add(claudeEvent);
            FirstLimitAt ??= claudeEvent is LimitReported ? DateTimeOffset.UtcNow : null;
        }
    }

    private async Task<ClaudeSession> StartAsync(ClaudeLaunch launch, CancellationToken ct)
    {
        var index = Launches.Count;
        Launches.Add(launch);
        LaunchTimes.Add(DateTimeOffset.UtcNow);
        if (BeforeStart is not null)
        {
            await BeforeStart(index);
        }

        Run.WriteScript(_scripts.Dequeue());
        return await ClaudeSession.StartAsync(launch, ct);
    }
}
