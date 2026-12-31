using FloorZero.Core.Guarding;
using FloorZero.Core.Repos;
using FloorZero.Engine;

namespace FloorZero.Host.Guarding;

// The commits a push would send
internal sealed class PushRange
{
    private const int MaxLog = 50 * 1024 * 1024;

    private static readonly string[] OtherRepoOptions = ["--git-dir", "--work-tree", "--namespace", "--bare"];

    private readonly string _folder;
    private readonly List<string> _sources = [];
    private readonly string _remote;

    private PushRange(string folder, string remote)
    {
        _folder = folder;
        _remote = remote;
    }

    // Null when the push sends nothing
    public static async Task<PushRange?> OfAsync(GitCommand git, CancellationToken ct)
    {
        var args = git.Args;
        if (args.Has("-n", "--dry-run")) return null;
        if (args.Has("--follow-tags", "--recurse-submodules", "--repo"))
            throw new PushRefusedException("git push mit --follow-tags, --recurse-submodules oder --repo wird nicht geprüft, lass die Option weg.");
        if (git.Call.Arguments.Any(a => OtherRepoOptions.Any(option => a.Text.StartsWith(option, StringComparison.Ordinal))))
            throw new PushRefusedException("Push mit anderem Git-Ordner wird nicht geprüft, benutze git -C ordner push.");
        if (git.Folder is not { } folder || !Directory.Exists(folder))
            throw new PushRefusedException("Der Ordner des Push ist unbekannt.");

        var range = new PushRange(folder, args.Positionals.First().Text);
        await range.CheckSettingsAsync(ct);
        await range.CheckRemoteAsync(ct);
        foreach (var push in git.Push!.Refs.Where(r => !r.Delete))
        {
            range._sources.Add(await range.ResolveAsync(push.Source, ct));
        }

        if (args.Has("--tags")) await range.AddTagsAsync(ct);
        return range._sources.Count == 0 ? null : range;
    }

    public async Task<string> ReadLogAsync(CancellationToken ct)
    {
        string[] arguments =
        [
            "--no-replace-objects", "-c", "core.quotePath=false", "log", "--format=%x00%H%n%B%x00", "--encoding=UTF-8", "--no-notes", "--no-show-signature",
            "-p", "--diff-merges=separate", "--root", "-U0", "--inter-hunk-context=0", "--text", "--no-ext-diff", "--no-textconv", "--no-color",
            "--no-renames", "--no-relative", "--submodule=short", "--ignore-submodules=none", "--src-prefix=a/", "--dst-prefix=b/",
            .. _sources, "--not", $"--remotes={_remote}", "--",
        ];
        return (await Git.RunAsync(_folder, arguments, ct, maxOutput: MaxLog)).EnsureSuccess().Output;
    }

    private async Task CheckSettingsAsync(CancellationToken ct)
    {
        var followsTags = await RunAsync(ct, "config", "--type=bool", "--get", "push.followTags");
        var submodules = await RunAsync(ct, "config", "--get", "push.recurseSubmodules");
        if (followsTags.Output.Trim() == "true" || submodules.Output.Trim() is "on-demand" or "only")
            throw new PushRefusedException("push.followTags oder push.recurseSubmodules schickt mehr als genannt, das wird nicht geprüft.");
    }

    private async Task CheckRemoteAsync(CancellationToken ct)
    {
        if (!(await RunAsync(ct, "remote")).EnsureSuccess().Lines.Contains(_remote))
            throw new PushRefusedException("Unbekanntes Remote, benutze den Namen eines eingerichteten Remotes.");

        // The tracking refs belong to the address that is read from
        var reads = await AddressesAsync(ct);
        var writes = await AddressesAsync(ct, "--push");
        if (writes.Count != 1 || reads.Any(address => address != writes[0]))
            throw new PushRefusedException("Das Remote liest und schreibt nicht dasselbe eine Repo, gib ihm eine Adresse.");
    }

    private async Task<List<string>> AddressesAsync(CancellationToken ct, params string[] direction)
    {
        var urls = (await RunAsync(ct, ["remote", "get-url", "--all", .. direction, _remote])).EnsureSuccess().Lines;
        return [.. urls.Select(url => RemoteAddress.Parse(url)?.Key ?? url)];
    }

    private async Task<string> ResolveAsync(string source, CancellationToken ct)
    {
        const string unknown = "Die Quelle des Push ist unbekannt oder kein Commit, ein Tag mit Nachricht wird nicht geprüft.";
        if (source.StartsWith('-')) throw new PushRefusedException(unknown);
        // A branch wins over other refs of the same name, as for git push
        var id = await RevisionAsync($"refs/heads/{source}", ct);
        if (id.ExitCode != 0) id = await RevisionAsync(source, ct);
        if (id.ExitCode != 0) throw new PushRefusedException(unknown);
        var type = await RunAsync(ct, "cat-file", "-t", id.Output.Trim());
        return type.Output.Trim() == "commit" ? id.Output.Trim() : throw new PushRefusedException(unknown);
    }

    private Task<GitResult> RevisionAsync(string name, CancellationToken ct) => RunAsync(ct, "rev-parse", "--verify", "--quiet", "--end-of-options", name);

    private async Task AddTagsAsync(CancellationToken ct)
    {
        var types = (await RunAsync(ct, "for-each-ref", "--format=%(objecttype)", "refs/tags")).EnsureSuccess().Lines;
        if (types.Any(type => type != "commit"))
            throw new PushRefusedException("Ein Tag mit Nachricht oder ohne Commit wird nicht geprüft, schiebe Tags einzeln ohne Nachricht.");
        if (types.Count > 0) _sources.Add("--tags");
    }

    private Task<GitResult> RunAsync(CancellationToken ct, params string[] arguments) => Git.RunAsync(_folder, arguments, ct);
}
