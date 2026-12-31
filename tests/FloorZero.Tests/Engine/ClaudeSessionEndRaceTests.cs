using System.Diagnostics;
using FloorZero.Engine.Claude;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

[Collection(typeof(EnvironmentCollection))]
public sealed class ClaudeSessionEndRaceTests : IAsyncDisposable
{
    private const int Sessions = 200;
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);
    // The handle release gives a stuck write 5 seconds before it closes the pipe
    private static readonly TimeSpan WaitingSendLimit = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan InterruptDeadline = TimeSpan.FromMilliseconds(500);

    private static readonly string Big = new('x', 512 * 1024);

    private readonly FakeClaudeRun _run = new();

    public ValueTask DisposeAsync() => _run.DisposeAsync();

    [Fact]
    public async Task Calls_around_the_end_never_hang_or_throw()
    {
        _run.WriteScript("{\"spawnWriter\":true}", "{\"sleepMs\":100}", "{\"exit\":0}");
        var token = TestContext.Current.CancellationToken;
        var interrupts = new List<TimeSpan>();
        await Parallel.ForAsync(0, Sessions, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = token }, async (index, _) =>
        {
            await using var session = await ClaudeSession.StartAsync(_run.Launch(), new DrainLimits(TimeSpan.FromMilliseconds(300), TimeSpan.FromSeconds(1)), token);
            await Task.Delay(index % 120, token);
            var calls = new List<Task>
            {
                Task.Run(() => Send(session), token),
                Task.Run(() => Send(session), token),
                Task.Run(async () =>
                {
                    var watch = Stopwatch.StartNew();
                    await session.InterruptAsync(InterruptDeadline, CancellationToken.None);
                    lock (interrupts)
                    {
                        interrupts.Add(watch.Elapsed);
                    }
                }, token),
                Task.Run(() => session.StopAsync(TimeSpan.FromSeconds(2)), token),
                Task.Run(() => session.StopAsync(TimeSpan.FromSeconds(2)), token),
                Task.Run(() => session.DisposeAsync().AsTask(), token),
            };

            await Task.WhenAll(calls).WaitAsync(Limit, token);
            await session.Exited.WaitAsync(Limit, token);
        });

        Assert.All(interrupts, elapsed => Assert.True(elapsed < InterruptDeadline + TimeSpan.FromSeconds(2), $"Interrupt took {elapsed}"));
    }

    [Fact]
    public async Task Small_sends_until_the_end_keep_the_exit_code()
    {
        _run.WriteScript([.. Enumerable.Repeat("{\"waitInput\":true}", 300), "{\"exit\":7}"]);
        var token = TestContext.Current.CancellationToken;
        for (var index = 0; index < 20; index++)
        {
            var session = await _run.StartAsync();
            var senders = Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
            {
                while (!session.Exited.IsCompleted)
                {
                    await SendText(session, "hello");
                }
            }, token));
            await Task.WhenAll(senders).WaitAsync(Limit, token);
            Assert.Equal(7, await session.Exited.WaitAsync(Limit, token));
        }
    }

    [Fact]
    public async Task Send_waiting_for_a_stuck_write_ends_with_the_process()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Needs a child that keeps the stdin pipe open");
        // A silent child, a writing one dies once stdout closes and frees the write
        _run.WriteScript("{\"spawnHolder\":true}", "{\"sleepMs\":300}", "{\"exit\":0}");
        var token = TestContext.Current.CancellationToken;
        await using var session = await ClaudeSession.StartAsync(_run.Launch(), new DrainLimits(TimeSpan.FromMilliseconds(300), TimeSpan.FromSeconds(1)), token);
        _ = session.SendAsync(Big, CancellationToken.None);
        await _run.WaitForChildAsync();

        var waiting = session.SendAsync("hello", CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(() => waiting.WaitAsync(WaitingSendLimit, token));
    }

    [Fact]
    public async Task Send_cancelled_by_the_caller_while_waiting_stays_a_cancellation()
    {
        _run.WriteScript("{\"sleepMs\":60000}");
        var token = TestContext.Current.CancellationToken;
        var session = await _run.StartAsync();
        _ = session.SendAsync(Big, CancellationToken.None);
        await Task.Delay(300, token);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        var cancelled = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => session.SendAsync("hello", cancellation.Token).WaitAsync(Limit, token));

        Assert.Equal(cancellation.Token, cancelled.CancellationToken);
    }

    private static Task Send(ClaudeSession session) => SendText(session, Big);

    private static async Task SendText(ClaudeSession session, string text)
    {
        try
        {
            await session.SendAsync(text, CancellationToken.None);
        }
        catch (InvalidOperationException)
        {
        }
    }
}
