namespace FloorZero.Core;

public static class AtomicFile
{
    public static void Write(string path, ReadOnlySpan<byte> content, Func<string, Stream>? create = null)
    {
        var folder = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        RemoveLeftovers(folder, Path.GetFileName(path));
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = create?.Invoke(temporary) ?? new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                stream.Write(content);
                if (stream is FileStream file)
                {
                    file.Flush(flushToDisk: true);
                }
            }

            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    // A stopped process leaves its temporary file behind
    private static void RemoveLeftovers(DirectoryInfo folder, string name)
    {
        foreach (var left in folder.EnumerateFiles($"{name}.*.tmp"))
        {
            try
            {
                left.Delete();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
