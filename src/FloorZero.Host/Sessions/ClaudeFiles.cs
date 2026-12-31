using System.Diagnostics;

namespace FloorZero.Host.Sessions;

// Area is the folder directly below .claude, empty for a file in .claude itself
public sealed record ClaudeFile(FileInfo File, string Area);

// Lasting when the content of the repo is the reason, not a moment on the disk
public sealed class ClaudeFilesRefusedException(string path, string reason, bool lasting) : Exception(reason)
{
    public string Path { get; } = path;

    public bool Lasting { get; } = lasting;
}

// Lists what Claude loads from .claude folders; links, depth and time end the listing
public sealed class ClaudeFiles(TimeSpan limit, IReadOnlySet<string> ignored)
{
    public const string Folder = ".claude";

    private const int MaxDepth = 64;
    private const string Unreadable = "ist nicht lesbar und lässt sich nicht prüfen.";

    private static readonly EnumerationOptions Entries = new() { AttributesToSkip = 0, IgnoreInaccessible = false };

    private static readonly string[] FromMainCheckout = ["agents", "commands", "skills"];

    // All that is loaded from a .claude folder below the start folder
    private static readonly string[] FromBelow = ["commands", "skills"];

    private readonly Stopwatch _clock = Stopwatch.StartNew();

    public IEnumerable<ClaudeFile> OfWorktree(string worktree) => Walk(new DirectoryInfo(worktree), 0, null, false);

    // A worktree takes from the main checkout what it has not got itself
    public IEnumerable<ClaudeFile> OfMainCheckout(string checkout, string worktree)
    {
        var claude = new DirectoryInfo(Path.Combine(checkout, Folder));
        RefuseLink(claude);
        foreach (var area in FromMainCheckout)
        {
            if (Directory.Exists(Path.Combine(worktree, Folder, area)))
            {
                continue;
            }

            var folder = new DirectoryInfo(Path.Combine(claude.FullName, area));
            RefuseLink(folder);
            foreach (var found in folder.Exists ? Walk(folder, 0, area, false) : [])
            {
                yield return found;
            }
        }
    }

    // Area is null outside of .claude
    private IEnumerable<ClaudeFile> Walk(DirectoryInfo folder, int depth, string? area, bool below)
    {
        foreach (var entry in EntriesOf(folder))
        {
            if (_clock.Elapsed >= limit)
            {
                throw new ClaudeFilesRefusedException(entry.FullName, "wurde nicht mehr geprüft, die Prüfung dauerte zu lange.", false);
            }

            if (below && area == "" && !FromBelow.Contains(entry.Name, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            var claude = area is not null || IsClaude(entry);
            var link = IsLink(entry);
            if (claude && link)
            {
                throw Link(entry);
            }

            if (entry is FileInfo file)
            {
                if (area is not null)
                {
                    yield return new ClaudeFile(file, area);
                }

                continue;
            }

            // Links outside of .claude are not followed
            if (link || entry.Name == ".git" || !claude && ignored.Contains(entry.FullName))
            {
                continue;
            }

            if (depth == MaxDepth)
            {
                throw new ClaudeFilesRefusedException(entry.FullName, "liegt zu tief, so weit wird nicht geprüft.", true);
            }

            if (area == "" && IsSettings(entry.Name))
            {
                throw new ClaudeFilesRefusedException(entry.FullName, Unreadable, false);
            }

            var inner = area switch { null => claude ? "" : null, "" => entry.Name.ToLowerInvariant(), _ => area };
            var deeper = below || area is null && claude && depth > 0;
            foreach (var found in Walk((DirectoryInfo)entry, depth + 1, inner, deeper))
            {
                yield return found;
            }
        }
    }

    public static bool IsSettings(string name) =>
        name.Equals("settings.json", StringComparison.OrdinalIgnoreCase)
        || name.Equals("settings.local.json", StringComparison.OrdinalIgnoreCase);

    private static FileSystemInfo[] EntriesOf(DirectoryInfo folder)
    {
        try
        {
            return folder.GetFileSystemInfos("*", Entries);
        }
        // A build may remove a folder while it is listed
        catch (DirectoryNotFoundException)
        {
            return [];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ClaudeFilesRefusedException(folder.FullName, Unreadable, false);
        }
    }

    private static bool IsClaude(FileSystemInfo entry) => entry.Name.Equals(Folder, StringComparison.OrdinalIgnoreCase);

    // Cloud placeholders are reparse points too, only a link has a target
    private static bool IsLink(FileSystemInfo entry) =>
        (int)entry.Attributes != -1 && entry.Attributes.HasFlag(FileAttributes.ReparsePoint) && entry.LinkTarget is not null;

    private static void RefuseLink(FileSystemInfo entry)
    {
        if (IsLink(entry))
        {
            throw Link(entry);
        }
    }

    private static ClaudeFilesRefusedException Link(FileSystemInfo entry) =>
        new(entry.FullName, "ist eine Verknüpfung, das ist in .claude nicht erlaubt.", true);
}
