using FloorZero.Core.Repos;

namespace FloorZero.Engine;

public sealed record RepoVerdict(bool Allowed, string Reason);

public static class RepoPolicy
{
    public static async Task<RepoVerdict> CheckAsync(string folder, IReadOnlyList<string> allowedOwners,
        IReadOnlyList<string> released, IReadOnlyList<string> blocked, CancellationToken ct,
        IReadOnlyDictionary<string, string>? gitVariables = null)
    {
        var git = new GitCalls(gitVariables);
        var blockedEntries = new List<RepoEntry>();
        foreach (var text in blocked)
        {
            if (RepoEntry.Parse(text, block: true) is not { } entry)
            {
                return Deny($"Der Sperrlisten-Eintrag \"{UserInfo.Strip(text)}\" ist nicht lesbar.");
            }

            blockedEntries.Add(entry);
        }

        var layout = await RepoLayout.ReadAsync(git, folder, ct);
        var remotes = layout is null ? null : await RepoRemotes.ReadUrlsAsync(git, folder, ct);
        if (layout is null || remotes is null)
        {
            return Deny("Der Ordner ist kein lesbares Git-Repo.");
        }

        if (await RepoLayout.RedirectsWorktreeAsync(git, folder, ct))
        {
            return Deny("Das Repo setzt core.worktree und wird deshalb nicht freigegeben.");
        }

        if (new[] { folder, layout.Top, layout.GitCommonDir }.Any(path => blockedEntries.Any(entry => entry.Contains(path))))
        {
            return Deny("Das Repo liegt in einem gesperrten Ordner.");
        }

        var releasedEntries = released.Select(text => RepoEntry.Parse(text)).OfType<RepoEntry>().ToList();
        if (remotes.Count == 0 && !releasedEntries.Any(entry => entry.IsRepositoryOf(layout.GitCommonDir)))
        {
            return Deny("Das Repo hat keine Gegenstelle.");
        }

        var extra = await RepoExtraUrls.ReadAsync(git, layout, remotes, ct);
        if (extra is null)
        {
            return Deny("Der Ordner ist kein lesbares Git-Repo.");
        }

        var addresses = new List<RemoteAddress>();
        foreach (var url in remotes.Concat(extra))
        {
            if (RemoteAddress.Parse(url) is not { } address)
            {
                return Deny("Eine Gegenstelle des Repos ist nicht lesbar.");
            }

            addresses.Add(address);
        }

        if (addresses.FirstOrDefault(address => blockedEntries.Any(entry => entry.Matches(address))) is { } onBlockList)
        {
            return Deny($"{onBlockList.Key} steht auf der Sperrliste.");
        }

        if (addresses.FirstOrDefault(address => !IsAllowed(address, allowedOwners, releasedEntries)) is { } foreign)
        {
            return Deny($"{foreign.Key} ist nicht freigegeben.");
        }

        return new RepoVerdict(true, "Alle Gegenstellen sind freigegeben.");
    }

    private static bool IsAllowed(RemoteAddress address, IReadOnlyList<string> allowedOwners, IReadOnlyList<RepoEntry> released) =>
        released.Any(entry => entry.Matches(address))
        || (address.Host == "github.com" && address.IsOwnerAndRepoOnly
            && allowedOwners.Contains(address.Owner, StringComparer.OrdinalIgnoreCase));

    private static RepoVerdict Deny(string reason) => new(false, reason);
}
