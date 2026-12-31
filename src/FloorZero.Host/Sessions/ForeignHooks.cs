using System.Diagnostics;
using System.Text.Json;

namespace FloorZero.Host.Sessions;

public sealed record HookFinding(string Text, bool Lasting);

public sealed class ForeignHooks(string worktree, TimeSpan? limit = null, TimeSpan? keptIgnored = null)
{
    private readonly TimeSpan _keptIgnored = keptIgnored ?? TimeSpan.FromSeconds(1);

    private static readonly TimeSpan DefaultLimit = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(200);

    private Answer? _ignored;

    // Null when nothing Claude loads could answer in place of the guard
    public HookFinding? Find()
    {
        var path = worktree;
        try
        {
            var time = limit ?? DefaultLimit;
            var files = new ClaudeFiles(time, Ignored(time));
            var main = MainCheckout.Of(worktree);
            foreach (var found in files.OfWorktree(worktree).Concat(main is null ? [] : files.OfMainCheckout(main, worktree)))
            {
                path = found.File.FullName;
                if (HookContent.Check(found) is { } reason)
                {
                    return About(path, reason, lasting: true);
                }
            }

            return null;
        }
        catch (ClaudeFilesRefusedException refusal)
        {
            return About(refusal.Path, refusal.Message, refusal.Lasting);
        }
        catch (JsonException)
        {
            return About(path, "ist kein gültiges JSON und lässt sich nicht prüfen.", lasting: false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return About(path, "ist nicht lesbar und lässt sich nicht prüfen.", lasting: false);
        }
    }

    // A file that is just being written gets a moment to become readable
    public async Task<HookFinding?> FindSettledAsync(CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            var finding = Find();
            if (finding is null or { Lasting: true } || clock.Elapsed >= Settle)
            {
                return finding;
            }

            await Task.Delay(Pause, ct);
        }
    }

    // Both checks of one call share the answer of git, the files are read each time
    private IReadOnlySet<string> Ignored(TimeSpan time)
    {
        var known = _ignored;
        if (known is null || Stopwatch.GetElapsedTime(known.Asked) >= _keptIgnored)
        {
            var asked = Stopwatch.GetTimestamp();
            _ignored = known = new Answer(IgnoredFolders.Of(worktree, time), asked);
        }

        return known.Folders;
    }

    private HookFinding About(string path, string reason, bool lasting)
    {
        var inWorktree = Path.GetRelativePath(worktree, path);
        return new HookFinding($"{(inWorktree.StartsWith("..", StringComparison.Ordinal) ? path : inWorktree)} {reason}", lasting);
    }

    private sealed record Answer(IReadOnlySet<string> Folders, long Asked);
}
