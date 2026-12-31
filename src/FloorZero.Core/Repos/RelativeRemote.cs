namespace FloorZero.Core.Repos;

public static class RelativeRemote
{
    public static bool IsRelative(string url) =>
        url.StartsWith("./", StringComparison.Ordinal) || url.StartsWith("../", StringComparison.Ordinal);

    public static string? Resolve(string baseUrl, string relative)
    {
        var current = baseUrl.TrimEnd('/');
        if (current.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
        {
            current = current[..^4];
        }

        while (true)
        {
            if (relative.StartsWith("./", StringComparison.Ordinal))
            {
                relative = relative[2..];
            }
            else if (relative.StartsWith("../", StringComparison.Ordinal))
            {
                var cut = current.LastIndexOf('/');
                if (cut < 0)
                {
                    return null;
                }

                current = current[..cut];
                relative = relative[3..];
            }
            else
            {
                return $"{current}/{relative}";
            }
        }
    }
}
