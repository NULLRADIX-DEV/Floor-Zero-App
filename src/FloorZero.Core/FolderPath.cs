namespace FloorZero.Core;

internal static class FolderPath
{
    public static StringComparison Comparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    // Both sides as the caller has resolved them
    public static bool IsInside(string path, string folder, bool includeFolderItself = true)
    {
        var inner = Path.TrimEndingDirectorySeparator(path);
        var outer = Path.TrimEndingDirectorySeparator(folder);
        if (inner.Equals(outer, Comparison)) return includeFolderItself;
        var prefix = Path.EndsInDirectorySeparator(outer) ? outer : outer + Path.DirectorySeparatorChar;
        return inner.StartsWith(prefix, Comparison);
    }
}
