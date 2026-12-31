using FloorZero.Engine.Claude;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class ClaudeSessionDrainTests : IAsyncDisposable
{
    private readonly FakeClaudeRun _run = new();

    public ValueTask DisposeAsync() => _run.DisposeAsync();

    [Fact]
    public async Task Child_that_keeps_writing_after_the_crash_does_not_hold_the_session_open()
    {
        _run.WriteScript("""{"spawnWriter":true}""", """{"exit":7}""");

        var session = await ClaudeSession.StartAsync(
            _run.Launch(), new DrainLimits(TimeSpan.FromMilliseconds(300), TimeSpan.FromSeconds(1)), TestContext.Current.CancellationToken);

        try
        {
            await session.Exited.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            await FakeClaudeRun.ReadAllAsync(session);
        }
        finally
        {
            await session.DisposeAsync();
        }
    }
}
