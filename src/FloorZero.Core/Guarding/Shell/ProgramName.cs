namespace FloorZero.Core.Guarding;

public static class ProgramName
{
    private static readonly string[] Extensions = [".exe", ".cmd", ".bat", ".ps1", ".com"];

    public static string Of(string program)
    {
        var name = program[(program.LastIndexOfAny(['/', '\\']) + 1)..].ToLowerInvariant();
        foreach (var extension in Extensions)
        {
            if (name.EndsWith(extension, StringComparison.Ordinal)) return name[..^extension.Length];
        }

        return name;
    }
}
