using FloorZero.Host.Sessions;

namespace FloorZero.Tests.Host.Sessions;

public sealed class SessionWritesTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Flush_waits_for_the_writes_in_order()
    {
        var gate = new TaskCompletionSource();
        var done = new List<int>();
        var writes = new SessionWrites(_ => { });
        writes.Add(async _ =>
        {
            await gate.Task;
            done.Add(1);
        });
        writes.Add(_ =>
        {
            done.Add(2);
            return Task.CompletedTask;
        });

        var flush = writes.FlushAsync(Token);
        Assert.False(flush.IsCompleted);
        gate.SetResult();
        await flush;

        Assert.Equal([1, 2], done);
    }

    [Fact]
    public async Task Failed_write_is_repeated_at_the_flush()
    {
        var tries = 0;
        var reports = new List<string>();
        var writes = new SessionWrites(reports.Add);
        writes.Add(_ => ++tries == 1 ? throw new IOException("gone") : Task.CompletedTask);

        await writes.FlushAsync(Token);

        Assert.Equal(2, tries);
        Assert.Empty(reports);
    }

    [Fact]
    public async Task Write_that_stays_broken_is_reported()
    {
        var reports = new List<string>();
        var writes = new SessionWrites(reports.Add);
        writes.Add(_ => throw new IOException("gone"));

        await writes.FlushAsync(Token);

        Assert.Single(reports);
    }
}
