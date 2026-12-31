using System.Diagnostics;

namespace FloorZero.Tests.Support;

public sealed class FakeClaudePathTests
{
    [Fact]
    public async Task Path_points_to_startable_program()
    {
        using var process = Process.Start(new ProcessStartInfo(FakeClaude.Path) { UseShellExecute = false })!;

        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, process.ExitCode);
    }
}
