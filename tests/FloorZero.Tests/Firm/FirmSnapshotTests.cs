using FloorZero.Core.Firm;

namespace FloorZero.Tests.Firm;

public sealed class FirmSnapshotTests
{
    [Fact]
    public void Snapshot_without_extras_has_empty_sets()
    {
        var firm = new FirmSnapshot(DateTimeOffset.UnixEpoch, AlarmOpen: false, [], [], []);

        Assert.Empty(firm.Mail);
        Assert.Empty(firm.CeoMail);
        Assert.Empty(firm.CalledHere);
        Assert.Empty(firm.AwaitingCeo);
        Assert.Empty(firm.Decided);
        Assert.Empty(firm.Interrupted);
        Assert.Empty(firm.Spent);
        Assert.Empty(firm.DevicesSeen);
        Assert.Empty(firm.DeviceNames);
    }
}
