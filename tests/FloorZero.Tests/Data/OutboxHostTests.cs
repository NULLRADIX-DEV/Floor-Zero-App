using System.Diagnostics;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class OutboxHostTests : IDisposable
{
    private static readonly string Host = Path.Combine(
        AppContext.BaseDirectory,
        OperatingSystem.IsWindows() ? "FloorZero.OutboxHost.exe" : "FloorZero.OutboxHost");

    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task Three_hosts_in_one_folder_lose_no_event()
    {
        var folder = Path.Combine(_temp.Path, "outbox");
        var results = Path.Combine(_temp.Path, "results");
        var hosts = new[] { "a", "b", "c" }.Select(name => Process.Start(new ProcessStartInfo(Host, [folder, results, name, "5"])
        {
            UseShellExecute = false,
        })!).ToList();

        foreach (var host in hosts)
        {
            await host.WaitForExitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(0, host.ExitCode);
        }

        var posted = ReadAll(results, "*.posted");
        var sent = ReadAll(results, "*.sent").ToHashSet();
        Assert.True(posted.Count > 100);
        Assert.All(posted, uid => Assert.Contains(uid, sent));
        Assert.Empty(ReadAll(results, "*.problems"));
    }

    private static List<string> ReadAll(string folder, string pattern) =>
        Directory.GetFiles(folder, pattern).SelectMany(File.ReadAllLines).ToList();
}
