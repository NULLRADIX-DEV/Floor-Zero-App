using System.ComponentModel;
using FloorZero.Engine;

namespace FloorZero.Host.Sessions;

// Claude loads no skills from folders git ignores
public static class IgnoredFolders
{
    // Empty when git cannot say, then everything is read
    public static IReadOnlySet<string> Of(string worktree, TimeSpan limit)
    {
        var ignored = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        using var stop = new CancellationTokenSource(limit);
        try
        {
            var listed = Run(worktree, ["ls-files", "--others", "--ignored", "--exclude-standard", "--directory", "-z"], stop.Token);
            var folders = listed.Output.Split('\0', StringSplitOptions.RemoveEmptyEntries)
                .Where(path => path.EndsWith('/'))
                .Select(path => path.TrimEnd('/'))
                .ToList();
            if (folders.Count > 0)
            {
                // The list also names folders that only hold ignored files, a rule has to name the folder itself
                var named = Run(worktree, ["check-ignore", "-z", "--stdin"], stop.Token, string.Concat(folders.Select(path => path + '\0')));
                foreach (var path in named.Output.Split('\0', StringSplitOptions.RemoveEmptyEntries))
                {
                    ignored.Add(Path.GetFullPath(Path.Combine(worktree, path)));
                }
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or Win32Exception or IOException or InvalidOperationException)
        {
            ignored.Clear();
        }

        return ignored;
    }

    private static GitResult Run(string worktree, string[] arguments, CancellationToken ct, string? input = null) =>
        Git.RunAsync(worktree, ["-c", "core.fsmonitor=false", .. arguments], ct, input: input).GetAwaiter().GetResult();
}
