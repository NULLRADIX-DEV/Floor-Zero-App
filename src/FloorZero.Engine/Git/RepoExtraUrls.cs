using FloorZero.Core.Repos;

namespace FloorZero.Engine;

internal static class RepoExtraUrls
{
    private const string Pattern = @"^(submodule\..+\.url|lfs\.(push)?url|remote\..+\.lfs(push)?url)$";

    public static async Task<IReadOnlyList<string>?> ReadAsync(GitCalls git, RepoLayout layout, IReadOnlyList<string> remoteUrls, CancellationToken ct)
    {
        var candidates = new List<string>();
        if (new[] { "remotes", "branches" }.Any(legacy => HasEntries(Path.Combine(layout.GitCommonDir, legacy))))
        {
            candidates.Add(RepoUrl.Unreadable);
        }

        foreach (var file in new string?[] { null, ".gitmodules", ".lfsconfig" })
        {
            if (file is not null && !File.Exists(Path.Combine(layout.Top, file)))
            {
                continue;
            }

            var values = await GitConfigValues.ReadAsync(git, layout.Top, Pattern, file, ct);
            if (values is null)
            {
                return null;
            }

            candidates.AddRange(values.SelectMany(value => Absolute(value, remoteUrls)));
        }

        return await RepoUrl.ResolveAllAsync(git, layout.Top, candidates, ct);
    }

    private static bool HasEntries(string folder) =>
        Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any();

    private static IEnumerable<string> Absolute(string value, IReadOnlyList<string> remoteUrls)
    {
        if (!RelativeRemote.IsRelative(value))
        {
            return [value];
        }

        return remoteUrls.Count == 0
            ? [RepoUrl.Unreadable]
            : remoteUrls.Select(remote => RelativeRemote.Resolve(remote, value) ?? RepoUrl.Unreadable);
    }
}
