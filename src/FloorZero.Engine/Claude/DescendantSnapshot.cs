using System.ComponentModel;
using System.Diagnostics;

namespace FloorZero.Engine.Claude;

internal sealed class DescendantSnapshot
{
    public static readonly DescendantSnapshot Empty = new([]);

    private readonly IReadOnlyList<(int Pid, string StartTime)> _members;

    private DescendantSnapshot(IReadOnlyList<(int Pid, string StartTime)> members) => _members = members;

    public static DescendantSnapshot Take(int rootPid) => OperatingSystem.IsLinux() ? new DescendantSnapshot(Collect(rootPid)) : Empty;

    internal static DescendantSnapshot Of(IEnumerable<(int Pid, string StartTime)> members) => new([.. members]);

    internal static string? StartTimeOf(int pid) => ReadStat(pid)?.StartTime;

    internal DescendantSnapshot Merge(DescendantSnapshot other) => new([.. _members.Union(other._members)]);

    public void KillSurvivors() => KillSurvivors(Kill);

    // Process id plus start time, so a reused id is never hit
    internal void KillSurvivors(Action<int> kill)
    {
        foreach (var (pid, startTime) in _members)
        {
            if (ReadStat(pid) is not { } stat || stat.StartTime != startTime)
            {
                continue;
            }

            try
            {
                kill(pid);
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or ArgumentException)
            {
            }
        }
    }

    private static List<(int Pid, string StartTime)> Collect(int rootPid)
    {
        var children = Directory.EnumerateDirectories("/proc")
            .Select(directory => int.TryParse(Path.GetFileName(directory), out var pid) ? pid : 0)
            .Where(pid => pid > 0)
            .Select(pid => (Pid: pid, Stat: ReadStat(pid)))
            .Where(entry => entry.Stat is not null)
            .ToLookup(entry => entry.Stat!.Value.Parent, entry => (entry.Pid, entry.Stat!.Value.StartTime));

        var found = new List<(int Pid, string StartTime)>();
        var queue = new Queue<int>([rootPid]);
        while (queue.TryDequeue(out var parent))
        {
            foreach (var child in children[parent])
            {
                found.Add(child);
                queue.Enqueue(child.Pid);
            }
        }

        return found;
    }

    private static (int Parent, string StartTime)? ReadStat(int pid)
    {
        try
        {
            var text = File.ReadAllText($"/proc/{pid}/stat");
            var fields = text[(text.LastIndexOf(')') + 2)..].Split(' ');
            return (int.Parse(fields[1]), fields[19]);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    private static void Kill(int pid)
    {
        using var process = Process.GetProcessById(pid);
        process.Kill();
    }
}
