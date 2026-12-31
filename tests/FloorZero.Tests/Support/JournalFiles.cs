namespace FloorZero.Tests.Support;

public static class JournalFiles
{
    public static IReadOnlyList<string> Paths(string folder) =>
        Directory.Exists(folder) ? Directory.GetFiles(folder, "*.jsonl") : [];

    public static IReadOnlyList<string> Lines(string folder) => Paths(folder).SelectMany(ReadLines).ToList();

    public static string Text(string folder) => string.Join('\n', Lines(folder));

    // A live writer holds its file, so readers must share it
    private static IEnumerable<string> ReadLines(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }
}
