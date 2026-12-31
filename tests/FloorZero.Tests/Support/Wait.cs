using System.Diagnostics;

namespace FloorZero.Tests.Support;

public static class Wait
{
    public static Task UntilAsync(Func<bool> condition) =>
        UntilAsync(() => Task.FromResult(condition()), TimeSpan.FromMilliseconds(1));

    public static async Task UntilAsync(Func<Task<bool>> condition, TimeSpan pause, TimeSpan? limit = null)
    {
        var watch = Stopwatch.StartNew();
        while (!await condition())
        {
            Assert.True(watch.Elapsed < (limit ?? TimeSpan.FromSeconds(10)), "The condition did not become true.");
            await Task.Delay(pause, TestContext.Current.CancellationToken);
        }
    }
}
