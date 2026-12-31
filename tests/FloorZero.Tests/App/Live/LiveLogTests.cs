using FloorZero.Host.App.Contracts;
using FloorZero.Host.App.Live;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.App.Live;

public sealed class LiveLogTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Known_number_gets_only_what_follows()
    {
        var log = new LiveLog();
        await using var window = new LiveWindow(log.Follow);
        await window.NextAsync();
        log.Publish(Note.Change("people", "ada", "one"), keeps: true);
        await window.NextAsync();
        await window.LeaveAsync();
        log.Publish(Note.Change("people", "ada", "two"), keeps: true);
        log.Publish(Note.Change("log", "1", "line"), keeps: false);

        window.Join();
        log.Publish(Note.Change("people", "ada", "three"), keeps: true);

        Assert.Equal(new Note("ada", "two"), Assert.Single((await window.NextChangeAsync()).Items));
        Assert.Equal("log", (await window.NextChangeAsync()).Name);
        Assert.Equal(new Note("ada", "three"), Assert.Single((await window.NextChangeAsync()).Items));
        Assert.Equal(1, window.FreshStarts);
    }

    [Fact]
    public async Task First_batch_comes_at_once_also_when_nothing_is_missing()
    {
        var log = new LiveLog();
        log.Publish(Note.Change("people", "ada", "one"), keeps: true);
        var epoch = (await FirstAsync(log, null, 0)).Epoch;

        var first = await FirstAsync(log, epoch, 1);

        Assert.Equal((epoch, 1, false), (first.Epoch, first.Seq, first.Fresh));
        Assert.Empty(first.Changes);
    }

    [Fact]
    public async Task Steps_beyond_the_size_limit_are_not_kept()
    {
        var log = new LiveLog(byteCapacity: 100);
        var epoch = (await FirstAsync(log, null, 0)).Epoch;
        for (var step = 1; step <= 3; step++) log.Publish(Note.Change("people", "ada", $"{step}"), keeps: true, bytes: 50);

        var kept = await FirstAsync(log, epoch, 1);
        var dropped = await FirstAsync(log, epoch, 0);

        Assert.Equal((2, false), (kept.Seq, kept.Fresh));
        Assert.Equal((3, true), (dropped.Seq, dropped.Fresh));
    }

    [Fact]
    public async Task Reader_that_waits_for_too_much_is_cut_off()
    {
        var log = new LiveLog(byteCapacity: 100);
        await using var window = new LiveWindow(log.Follow);
        await window.NextAsync();
        for (var step = 1; step <= 3; step++) log.Publish(Note.Change("people", "ada", $"{step}"), keeps: true, bytes: 50);

        await window.NextAsync();
        await window.NextAsync();

        await Assert.ThrowsAsync<TooSlowException>(window.NextAsync);
    }

    [Fact]
    public async Task One_large_step_reaches_a_reader_that_keeps_up()
    {
        var log = new LiveLog(byteCapacity: 100);
        await using var window = new LiveWindow(log.Follow);
        await window.NextAsync();

        for (var step = 1; step <= 3; step++)
        {
            log.Publish(Note.Change("people", "ada", $"{step}"), keeps: true, bytes: 500);
            Assert.Equal(step, (await window.NextAsync()).Seq);
        }
    }

    [Fact]
    public async Task Unknown_epoch_gets_a_fresh_start()
    {
        var log = new LiveLog();
        log.Publish(Note.Change("people", "ada", "one"), keeps: true);
        log.Publish(Note.Change("people", "bob", "one"), keeps: true);
        log.Publish(Note.Change("orders", "1", "one"), keeps: true);
        log.Publish(Note.Change("people", "ada", "two"), keeps: true);
        log.Publish(Note.Gone("people", "bob"), keeps: true);
        log.Publish(Note.Gone("orders", "1"), keeps: true);
        var epoch = (await FirstAsync(log, null, 0)).Epoch;

        foreach (var (known, after) in new (Guid?, long)[] { (null, 0), (null, 6), (Guid.NewGuid(), 0), (Guid.NewGuid(), 6), (epoch, 7), (epoch, -1) })
        {
            var first = await FirstAsync(log, known, after);

            Assert.Equal((epoch, 6, true), (first.Epoch, first.Seq, first.Fresh));
            Assert.Equal(["people", "orders"], first.Changes.Select(change => change.Name));
            Assert.All(first.Changes, change => Assert.Empty(change.Removed!));
            Assert.Equal(new Note("ada", "two"), Assert.Single(first.Changes[0].Items));
            Assert.Empty(first.Changes[1].Items);
        }
    }

    [Fact]
    public async Task Too_old_number_gets_a_fresh_start()
    {
        var log = new LiveLog(capacity: 3);
        var epoch = (await FirstAsync(log, null, 0)).Epoch;
        for (var step = 1; step <= 5; step++) log.Publish(Note.Change("people", "ada", $"{step}"), keeps: true);

        var oldest = await FirstAsync(log, epoch, 2);
        var older = await FirstAsync(log, epoch, 1);

        Assert.Equal((3, false), (oldest.Seq, oldest.Fresh));
        Assert.Equal((5, true), (older.Seq, older.Fresh));
        Assert.Equal(new Note("ada", "5"), Assert.Single(Assert.Single(older.Changes).Items));
    }

    [Fact]
    public async Task Nothing_is_lost_between_state_and_live()
    {
        const int steps = 1000;
        var log = new LiveLog();
        var random = new Random(5);
        var reached = Enumerable.Range(0, steps + 1).Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToList();
        var windows = Enumerable.Range(0, 50).Select(_ => new LiveWindow(log.Follow)).ToList();
        var following = windows.Select(window => FollowAsync(window, random.Next(steps), random.Next(steps))).ToList();

        await Task.Run(
            () =>
            {
                for (var step = 1; step <= steps; step++)
                {
                    var (name, id) = (step % 3 == 0 ? "orders" : "people", $"{step % 7}");
                    if (step % 10 == 0) log.Publish(Note.Change("log", $"{step}", "line"), keeps: false);
                    else log.Publish(step % 5 == 0 ? Note.Gone(name, id) : Note.Change(name, id, $"{step}"), keeps: true);
                    reached[step].SetResult();
                }
            },
            Ct);
        await Task.WhenAll(following);

        await using var late = new LiveWindow(log.Follow);
        await late.NextAsync();
        Assert.NotEmpty(late.Items);
        Assert.All(windows, window =>
        {
            Assert.Equal(steps, window.Seq);
            Assert.Equal(1, window.FreshStarts);
            Assert.Equal(late.Items, window.Items);
        });

        async Task FollowAsync(LiveWindow window, int joinsAt, int leavesAt)
        {
            if (joinsAt > 0) await reached[joinsAt].Task;
            await window.NextAsync();
            while (window.Seq < steps)
            {
                try
                {
                    await window.NextAsync();
                }
                catch (TooSlowException)
                {
                    await window.LeaveAsync();
                }

                if (window.Seq == leavesAt) await window.LeaveAsync();
            }

            await window.LeaveAsync();
        }
    }

    [Fact]
    public async Task Slow_reader_is_cut_off_and_can_return()
    {
        var log = new LiveLog(capacity: 10, readerCapacity: 3);
        await using var slow = new LiveWindow(log.Follow);
        await using var quick = new LiveWindow(log.Follow);
        await slow.NextAsync();
        await quick.NextAsync();

        for (var step = 1; step <= 4; step++)
        {
            log.Publish(Note.Change("people", "ada", $"{step}"), keeps: true);
            await quick.NextAsync();
        }

        for (var step = 1; step <= 3; step++) Assert.Equal(step, (await slow.NextAsync()).Seq);
        await Assert.ThrowsAsync<TooSlowException>(slow.NextAsync);

        slow.Join();
        Assert.Equal(4, (await slow.NextAsync()).Seq);
        Assert.Equal(1, slow.FreshStarts);
        Assert.Equal(quick.Items, slow.Items);
    }

    [Fact]
    public void Cut_off_reader_counts_no_longer()
    {
        var log = new LiveLog(readerCapacity: 1);
        log.Follow(null, 0);

        log.Publish(Note.Change("people", "ada", "one"), keeps: true);
        Assert.True(log.HasReaders);
        log.Publish(Note.Change("people", "ada", "two"), keeps: true);

        Assert.False(log.HasReaders);
    }

    [Fact]
    public async Task Long_way_back_is_not_too_slow()
    {
        var log = new LiveLog(capacity: 10, readerCapacity: 3);
        await using var window = new LiveWindow(log.Follow);
        await window.NextAsync();
        await window.LeaveAsync();
        for (var step = 1; step <= 10; step++) log.Publish(Note.Change("people", "ada", $"{step}"), keeps: true);

        window.Join();
        for (var step = 11; step <= 13; step++) log.Publish(Note.Change("people", "ada", $"{step}"), keeps: true);

        while (window.Seq < 13) await window.NextAsync();
        Assert.Equal(1, window.FreshStarts);
    }

    [Fact]
    public async Task Flow_is_not_part_of_a_fresh_start()
    {
        var log = new LiveLog();
        log.Publish(Note.Change("log", "1", "line"), keeps: false);
        log.Publish(Note.Change("people", "ada", "one"), keeps: true);

        var first = await FirstAsync(log, null, 0);

        Assert.Equal(2, first.Seq);
        Assert.Equal("people", Assert.Single(first.Changes).Name);
    }

    [Fact]
    public async Task Fresh_start_does_not_change_afterwards()
    {
        var log = new LiveLog();
        log.Publish(Note.Change("people", "ada", "one"), keeps: true);

        var first = await FirstAsync(log, null, 0);
        log.Publish(Note.Change("people", "bob", "one"), keeps: true);

        Assert.Single(Assert.Single(first.Changes).Items);
    }

    [Fact]
    public async Task Start_over_waits_for_the_last_reader_and_forgets_everything()
    {
        var log = new LiveLog();
        await using var window = new LiveWindow(log.Follow);
        log.Publish(Note.Change("people", "ada", "one"), keeps: true);
        await window.NextAsync();
        var before = window.Epoch;

        Assert.True(log.HasReaders);
        Assert.False(log.StartOver());

        await window.LeaveAsync();
        Assert.False(log.HasReaders);
        Assert.True(log.StartOver());

        var first = await window.NextAsync();
        Assert.NotEqual(before, first.Epoch);
        Assert.Equal((0, true), (first.Seq, first.Fresh));
        Assert.Empty(first.Changes);
    }

    private static async Task<LiveBatch> FirstAsync(LiveLog log, Guid? epoch, long after) => await log.Follow(epoch, after).FirstAsync(Ct);
}
