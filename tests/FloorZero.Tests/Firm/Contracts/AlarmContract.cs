using FloorZero.Core.Firm;

namespace FloorZero.Tests.Firm.Contracts;

public abstract class AlarmContract : FirmContract
{
    private Task RaiseAsync(Guid alarm) => Stores.Alarm.RaiseAsync(alarm, Device, Ct);

    private Task<AlarmState> FindAsync(Guid alarm) => Stores.Alarm.FindAsync(alarm, Ct);

    [Fact]
    public async Task Alarm_stays_open_until_released()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await RaiseAsync(first);
        await RaiseAsync(first);
        await RaiseAsync(second);
        Assert.Equal(AlarmState.Open, await FindAsync(first));
        Assert.True((await SnapshotAsync()).AlarmOpen);

        await Stores.Alarm.ReleaseAsync(Ct);
        await RaiseAsync(first);

        Assert.Equal((AlarmState.Released, AlarmState.Released), (await FindAsync(first), await FindAsync(second)));
        Assert.False((await SnapshotAsync()).AlarmOpen);
    }

    [Fact]
    public async Task Unknown_alarm_is_unknown()
    {
        Assert.Equal(AlarmState.Unknown, await FindAsync(Guid.NewGuid()));
        Assert.Null(await Stores.Alarm.FindOpenAsync(Ct));
        Assert.False((await SnapshotAsync()).AlarmOpen);
    }

    [Fact]
    public async Task Newest_open_alarm_is_found()
    {
        await RaiseAsync(Guid.NewGuid());
        var newest = Guid.NewGuid();
        await RaiseAsync(newest);

        Assert.Equal(newest, await Stores.Alarm.FindOpenAsync(Ct));

        await Stores.Alarm.ReleaseAsync(Ct);
        Assert.Null(await Stores.Alarm.FindOpenAsync(Ct));
    }
}
