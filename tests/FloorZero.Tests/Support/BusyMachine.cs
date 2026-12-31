using System.Diagnostics;

namespace FloorZero.Tests.Support;

// One busy process per core, so only for a collection that runs alone
public sealed class BusyMachine : IDisposable
{
    private readonly List<Process> _busy =
        [.. Enumerable.Range(0, Environment.ProcessorCount).Select(_ => Process.Start(new ProcessStartInfo(FakeClaude.Path, "--burn") { CreateNoWindow = true })!)];

    public void Dispose()
    {
        foreach (var process in _busy)
        {
            process.Kill();
            process.WaitForExit();
            process.Dispose();
        }
    }
}
