namespace FloorZero.Core.Guarding;

public sealed record PushRef(string Source, string Destination, bool Forced, bool Delete);

public sealed record GitPush(IReadOnlyList<PushRef> Refs, bool Force)
{
    private static readonly string[] ProtectedBranches = ["main", "master"];

    internal static readonly OptionSet Options = OptionSet.Strict(
        "-o --push-option --receive-pack --exec --repo",
        "-f --force -n --dry-run -u --set-upstream -q --quiet -v --verbose -d --delete --force-with-lease --force-if-includes --no-force-with-lease " +
        "--no-force-if-includes --no-verify --verify --follow-tags --no-follow-tags --atomic --no-atomic --prune --porcelain --progress --no-progress --no-thin " +
        "--thin --signed --no-signed --tags --all --mirror --recurse-submodules --no-recurse-submodules -4 -6 --ipv4 --ipv6 --no-prune");

    public static bool IsProtected(string branch) => ProtectedBranches.Contains(branch);

    internal static GitPush Of(ParsedArgs args)
    {
        const string hint = "git push braucht Remote und Zweig, zum Beispiel git push origin feature/x";
        if (args.Unknown.Count > 0) throw new UnclearException($"Die Option {args.Unknown[0]} von git push ist nicht lesbar, schreibe sie ausgeschrieben. {hint}");
        if (args.Has("--all", "--mirror")) throw new UnclearException($"git push --all und --mirror sind nicht lesbar. {hint}");
        var force = args.Has("-f", "--force", "--force-with-lease", "--force-if-includes");
        var tags = args.Has("--tags");
        if (tags && force) throw new UnclearException($"git push --tags mit Force ist nicht lesbar. {hint}");
        var deleting = args.Has("-d", "--delete");
        var specs = args.Positionals.Skip(1).ToList();
        if (args.Positionals.Count == 0 || specs.Count == 0 && !tags) throw new UnclearException(hint);
        if (args.Positionals.Any(p => p.Dynamic || p.Glob)) throw new UnclearException($"git push braucht ausgeschriebene Namen. {hint}");
        var refs = specs.Select(s => RefOf(s.Text, deleting, hint)).ToList();
        return new GitPush(args.Has("-n", "--dry-run") ? [] : refs, force);
    }

    private static PushRef RefOf(string spec, bool deleting, string hint)
    {
        var forced = spec.StartsWith('+');
        var text = spec.TrimStart('+');
        if (text.Contains('*') || text is "HEAD" or "@" || text.StartsWith("HEAD", StringComparison.Ordinal) || text.Contains(":HEAD", StringComparison.Ordinal))
            throw new UnclearException($"HEAD und Platzhalter sind nicht lesbar. {hint}");
        var colon = text.IndexOf(':');
        if (text.Length == 0 || colon >= 0 && colon == text.Length - 1) throw new UnclearException($"Ein Refspec ohne Zielzweig ist nicht lesbar. {hint}");
        var source = colon < 0 ? text : text[..colon];
        var destination = colon < 0 ? text : text[(colon + 1)..];
        var remove = deleting || source.Length == 0;
        return new PushRef(source, Branch(destination), forced, remove);
    }

    private static string Branch(string name)
    {
        foreach (var prefix in new[] { "refs/heads/", "heads/" })
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal)) return name[prefix.Length..];
        }

        return name;
    }

    public IEnumerable<PushRef> ToProtected => Refs.Where(r => IsProtected(r.Destination));

    public bool Rewrites => ToProtected.Any(r => Force || r.Forced || r.Delete);
}
