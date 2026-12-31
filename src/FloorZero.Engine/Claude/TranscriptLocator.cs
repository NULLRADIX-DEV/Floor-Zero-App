namespace FloorZero.Engine.Claude;

public static class TranscriptLocator
{
    public static string? Find(string configDirectory, string sessionId)
    {
        if (sessionId.Length == 0 || !sessionId.All(IsIdCharacter))
        {
            return null;
        }

        var projects = Path.Combine(configDirectory, "projects");
        if (!Directory.Exists(projects))
        {
            return null;
        }

        return Directory.EnumerateDirectories(projects)
            .Select(directory => Path.Combine(directory, $"{sessionId}.jsonl"))
            .Where(File.Exists)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    private static bool IsIdCharacter(char character) => char.IsAsciiLetterOrDigit(character) || character is '-' or '_';
}
