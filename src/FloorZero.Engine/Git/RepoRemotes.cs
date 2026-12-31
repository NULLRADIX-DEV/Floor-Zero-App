namespace FloorZero.Engine;

internal static class RepoRemotes
{
    private const string RawUrls = @"^remote\..+\.(push)?url$";
    private const string RemoteReferences = @"^(branch\..+\.(remote|pushremote)|remote\.pushdefault)$";

    public static async Task<IReadOnlyList<string>?> ReadUrlsAsync(GitCalls git, string folder, CancellationToken ct)
    {
        var listed = await git.RunAsync(folder, ["remote"], ct);
        if (listed.ExitCode != 0)
        {
            return null;
        }

        var names = listed.Lines;
        var urls = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            foreach (var mode in new[] { Array.Empty<string>(), ["--push"] })
            {
                var result = await git.RunAsync(folder, ["remote", "get-url", .. mode, "--all", "--", name], ct);
                if (result.ExitCode != 0)
                {
                    return null;
                }

                urls.UnionWith(result.Lines);
            }
        }

        var raw = await GitConfigValues.ReadAsync(git, folder, RawUrls, null, ct);
        var references = await GitConfigValues.ReadAsync(git, folder, RemoteReferences, null, ct);
        if (raw is null || references is null)
        {
            return null;
        }

        var resolved = await RepoUrl.ResolveAllAsync(git, folder, raw.Concat(references.Where(value => value != "." && !names.Contains(value))), ct);
        if (resolved is null)
        {
            return null;
        }

        urls.UnionWith(resolved);
        return [.. urls];
    }
}
