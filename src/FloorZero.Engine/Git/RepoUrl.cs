namespace FloorZero.Engine;

internal static class RepoUrl
{
    public const string Unreadable = "<unreadable>";

    private const string PushRewrites = @"^url\..+\.pushinsteadof$";
    private const string PushSuffix = ".pushinsteadof";

    public static async Task<IReadOnlyList<string>?> ResolveAllAsync(GitCalls git, string folder, IEnumerable<string> values, CancellationToken ct)
    {
        var rewrites = await GitConfigValues.ReadPairsAsync(git, folder, PushRewrites, null, ct);
        if (rewrites is null)
        {
            return null;
        }

        var urls = new List<string>();
        foreach (var value in values)
        {
            urls.Add(value);
            if (value == Unreadable)
            {
                continue;
            }

            if (PushRewrite(value, rewrites) is { } pushed)
            {
                urls.Add(pushed);
            }

            var resolved = await git.RunAsync(folder, ["ls-remote", "--get-url", "--", value], ct);
            if (resolved.ExitCode != 0)
            {
                return null;
            }

            urls.AddRange(resolved.Lines);
        }

        return urls;
    }

    private static string? PushRewrite(string value, IReadOnlyList<(string Key, string Value)> rewrites)
    {
        var longest = rewrites.Where(rewrite => value.StartsWith(rewrite.Value, StringComparison.Ordinal))
            .OrderByDescending(rewrite => rewrite.Value.Length)
            .Cast<(string Key, string Value)?>()
            .FirstOrDefault();
        return longest is { } match
            ? match.Key["url.".Length..^PushSuffix.Length] + value[match.Value.Length..]
            : null;
    }
}
