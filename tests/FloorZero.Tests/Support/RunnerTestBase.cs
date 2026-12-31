using FloorZero.Engine.Accounts;

namespace FloorZero.Tests.Support;

public abstract class RunnerTestBase : IAsyncDisposable
{
    protected const string Continue = "Mach genau dort weiter. Prüfe zuerst den Stand im Arbeitsordner.";

    protected static readonly DateTimeOffset Reset = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.AddHours(2).ToUnixTimeSeconds());
    protected static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private readonly List<RunnerHarness> _harnesses = [];

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var harness in _harnesses)
        {
            await harness.DisposeAsync();
        }
    }

    protected static Task WaitForInputsAsync(RunnerHarness harness, int count) =>
        FakeClaudeLog.WaitForAsync(harness.Run.LogPath, log => log.Count(entry => entry.HasKind("input")) >= count, Token);

    // The loop reads the clock itself, so a test steps it until the condition holds
    protected static Task AdvanceUntilAsync(ManualTimeProvider time, Func<bool> done, TimeSpan step) => Wait.UntilAsync(
        () =>
        {
            if (done())
            {
                return Task.FromResult(true);
            }

            time.Advance(step);
            return Task.FromResult(false);
        },
        TimeSpan.FromMilliseconds(10));

    protected RunnerHarness Harness(
        string? apiKey = null, StuckLimits? limits = null, int? maxParallel = null, ApiKeyStore? store = null, TimeProvider? time = null, RunnerHarness? sharing = null)
    {
        var harness = new RunnerHarness(apiKey, limits, maxParallel, store, time, sharing);
        _harnesses.Add(harness);
        return harness;
    }
}
