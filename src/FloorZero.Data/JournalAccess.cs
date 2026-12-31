namespace FloorZero.Data;

internal sealed record JournalAccess(
    Func<string, Stream> Create,
    Func<string, Stream> OpenRead,
    Action<string> Delete,
    Func<string, string, string[]> List)
{
    public static JournalAccess Disk { get; } = new(
        // Unbuffered: every line reaches the operating system before Append returns
        path => new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, bufferSize: 0),
        // Exclusive open fails while a live process still writes the file
        path => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None),
        File.Delete,
        Directory.GetFiles);
}
