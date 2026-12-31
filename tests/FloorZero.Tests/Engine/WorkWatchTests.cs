using FloorZero.Core.Events;
using FloorZero.Engine.Accounts;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class WorkWatchTests
{
    private readonly ManualTimeProvider _time = new();

    // A deadline that fires anyway would be armed again at once, over and over
    [Fact]
    public void No_limit_runs_while_a_message_is_waiting()
    {
        var messages = new RunMessages("Arbeite");
        var deadlines = 0;
        using var work = new WorkWatch(messages, _time, StuckLimits.Default, () => deadlines++);
        work.See(new TurnEnded("s1", false, "eins", 0, null, null));
        work.See(new BackgroundTasksChanged(1));
        work.Arm();

        _time.Advance(StuckLimits.Default.TasksWait * 2);

        Assert.Equal(0, deadlines);
        Assert.Null(work.Overdue());
    }
}
