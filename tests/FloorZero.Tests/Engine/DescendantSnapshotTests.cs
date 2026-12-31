using System.ComponentModel;
using System.Diagnostics;
using FloorZero.Engine.Claude;

namespace FloorZero.Tests.Engine;

public sealed class DescendantSnapshotTests
{
    [Fact]
    public async Task One_failing_kill_does_not_stop_the_others()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The snapshot reads /proc");
        using var first = Process.Start("sleep", "60")!;
        using var second = Process.Start("sleep", "60")!;
        try
        {
            var snapshot = DescendantSnapshot.Of(
                [(first.Id, DescendantSnapshot.StartTimeOf(first.Id)!), (second.Id, DescendantSnapshot.StartTimeOf(second.Id)!)]);

            snapshot.KillSurvivors(pid =>
            {
                if (pid == first.Id)
                {
                    throw new Win32Exception(13);
                }

                second.Kill();
            });

            await second.WaitForExitAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.True(second.HasExited);
            Assert.False(first.HasExited);
        }
        finally
        {
            first.Kill();
            second.Kill();
        }
    }

    [Fact]
    public async Task Merged_snapshot_keeps_the_members_of_both()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The snapshot reads /proc");
        using var first = Process.Start("sleep", "60")!;
        using var second = Process.Start("sleep", "60")!;
        try
        {
            var older = DescendantSnapshot.Of([(first.Id, DescendantSnapshot.StartTimeOf(first.Id)!)]);
            var newer = DescendantSnapshot.Of([(second.Id, DescendantSnapshot.StartTimeOf(second.Id)!)]);

            older.Merge(newer).KillSurvivors();

            await Task.WhenAll(first.WaitForExitAsync(TestContext.Current.CancellationToken), second.WaitForExitAsync(TestContext.Current.CancellationToken))
                .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.True(first.HasExited && second.HasExited);
        }
        finally
        {
            first.Kill();
            second.Kill();
        }
    }
}
