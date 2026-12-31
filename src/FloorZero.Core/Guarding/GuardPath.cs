namespace FloorZero.Core.Guarding;

public static class GuardPath
{
    private const int MaxLinks = 40;

    public static string Normalize(string path, string? baseDirectory = null)
    {
        var text = StripExtendedPrefix(ExpandHome(path));
        return Path.IsPathFullyQualified(text) || string.IsNullOrEmpty(baseDirectory)
            ? Path.GetFullPath(text)
            : Path.GetFullPath(text, Path.GetFullPath(StripExtendedPrefix(baseDirectory)));
    }

    public static string Resolve(string path)
    {
        var normalized = Normalize(path);
        var root = Path.GetPathRoot(normalized)!;
        var pending = new Stack<string>(SplitParts(normalized[root.Length..]).Reverse());
        var current = root;
        var links = 0;
        while (pending.Count > 0)
        {
            var part = pending.Pop();
            if (part == ".") continue;
            if (part == "..")
            {
                current = Path.GetDirectoryName(current.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? root;
                continue;
            }

            var candidate = Path.Combine(current, part);
            var (target, exists) = Probe(candidate);
            if (target is null)
            {
                current = candidate;
                if (exists) continue;
                return pending.Count == 0 ? current : Path.Combine(current, string.Join(Path.DirectorySeparatorChar, pending));
            }

            if (++links > MaxLinks) throw new IOException("too many symbolic links");
            var resolved = Normalize(StripExtendedPrefix(target), current);
            current = Path.GetPathRoot(resolved)!;
            foreach (var step in SplitParts(resolved[current.Length..]).Reverse()) pending.Push(step);
        }

        return current;
    }

    public static bool IsInside(string path, string folder, LinkCache? links = null, bool includeFolderItself = true)
    {
        Func<string, string> resolve = links is null ? Resolve : links.Resolve;
        return FolderPath.IsInside(resolve(path), resolve(folder), includeFolderItself);
    }

    public static string ExpandHome(string path)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (home.Length == 0) return path;
        if (path == "~") return home;
        return path.StartsWith("~/", StringComparison.Ordinal) || path.StartsWith("~\\", StringComparison.Ordinal)
            ? Path.Combine(home, path[2..])
            : path;
    }

    private static string[] SplitParts(string path) =>
        path.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

    private static (string? Target, bool Exists) Probe(string path)
    {
        try
        {
            var info = new FileInfo(path);
            var attributes = info.Attributes;
            if ((int)attributes == -1) return (null, false);
            return ((attributes & FileAttributes.ReparsePoint) != 0 ? info.LinkTarget ?? new DirectoryInfo(path).LinkTarget : null, true);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return (null, false);
        }
    }

    private static string StripExtendedPrefix(string path)
    {
        if (!OperatingSystem.IsWindows()) return path;
        foreach (var prefix in new[] { @"\\?\", @"\\.\", @"\??\", "//?/", "//./" })
        {
            if (!path.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var rest = path[prefix.Length..];
            return rest.StartsWith("UNC\\", StringComparison.OrdinalIgnoreCase) ? @"\\" + rest[4..] : rest;
        }

        return path;
    }
}
