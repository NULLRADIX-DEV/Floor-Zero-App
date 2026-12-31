using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class RetryScheduleTests
{
    private readonly ManualTimeProvider _time = new();

    [Fact]
    public void Delay_doubles_up_to_30_seconds()
    {
        var retries = new RetrySchedule<string>(_time);

        foreach (var wait in new[] { 250, 500, 1000, 2000, 4000, 8000, 16000, 30000, 30000 })
        {
            retries.Delay("a");
            _time.Advance(TimeSpan.FromMilliseconds(wait - 1));
            Assert.False(retries.IsDue("a"));
            _time.Advance(TimeSpan.FromMilliseconds(1));
            Assert.True(retries.IsDue("a"));
        }
    }

    [Fact]
    public void Clock_that_is_set_back_does_not_stop_retries()
    {
        var retries = new RetrySchedule<string>(_time);
        retries.Delay("a");

        _time.SetBack(TimeSpan.FromDays(1));
        _time.Advance(TimeSpan.FromMilliseconds(250));

        Assert.True(retries.IsDue("a"));
    }

    [Fact]
    public void Pruned_key_is_forgotten()
    {
        var retries = new RetrySchedule<string>(_time);
        retries.Delay("gone");
        retries.Delay("present");

        retries.Prune(["present"]);

        Assert.True(retries.IsDue("gone"));
        Assert.False(retries.IsDue("present"));
    }
}
