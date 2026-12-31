namespace FloorZero.Engine;

public static class ProgramSearch
{
    // Relative entries are left out, so nothing is ever taken from the current folder
    public static IReadOnlyList<string> Folders(string? searchPath, params string[] more) =>
    [
        .. (searchPath ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(folder => folder.Trim('"'))
            .Concat(more)
            .Where(Path.IsPathFullyQualified),
    ];

    public static string? FirstFile(IEnumerable<string> folders, string name) =>
        folders.Select(folder => Path.Combine(folder, name)).FirstOrDefault(File.Exists);
}
