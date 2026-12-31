namespace FloorZero.Core.Repos;

public static class RealPath
{
    public static string Resolve(string path, int depth = 0)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full) ?? "";
        var current = root;
        foreach (var part in full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            if (depth < 8 && new DirectoryInfo(current) is { LinkTarget: not null } link && link.ResolveLinkTarget(returnFinalTarget: true) is { } target)
            {
                current = Resolve(target.FullName, depth + 1);
            }
        }

        return Path.TrimEndingDirectorySeparator(current);
    }
}
