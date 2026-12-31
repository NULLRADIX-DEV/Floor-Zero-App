namespace FloorZero.Tests.Support;

public sealed class TempFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("floorzero-").FullName;

    // Links are skipped so the walk never leaves the folder; hidden files stay in
    private static readonly EnumerationOptions OwnFiles = new()
    {
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    public void Dispose()
    {
        // Git marks object files read-only, which blocks deletion on Windows
        foreach (var file in Directory.EnumerateFiles(Path, "*", OwnFiles))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        DeleteWhenReleased();
    }

    // A killed process can hold its working folder for a moment on Windows
    private void DeleteWhenReleased()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Delete(Path, recursive: true);
                return;
            }
            catch (IOException) when (attempt < 20)
            {
                Thread.Sleep(250);
            }
        }
    }
}
