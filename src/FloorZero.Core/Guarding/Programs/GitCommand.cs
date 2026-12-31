namespace FloorZero.Core.Guarding;

public sealed record GitCommand(ShellCall Call, string Subcommand, ParsedArgs Args, string? Folder, GitPush? Push, IReadOnlyList<ShellWord> Directories)
{
    internal static readonly OptionSet GlobalOptions = OptionSet.Strict(
        "-C -c --git-dir --work-tree --namespace --config-env --exec-path --super-prefix",
        "--no-pager -p --paginate -P --no-replace-objects --bare --literal-pathspecs --glob-pathspecs --noglob-pathspecs --icase-pathspecs --no-optional-locks --no-lazy-fetch -v --version -h --help");

    private static readonly OptionSet CloneOptions = OptionSet.Strict(
        "-b --branch --depth -o --origin --reference --separate-git-dir -c --config --template -j --jobs --filter --server-option -u --upload-pack --shallow-since --shallow-exclude --revision --bundle-uri --ref-format",
        "--bare --mirror --recursive --recurse-submodules --single-branch --no-single-branch --no-checkout -n --no-tags --shallow-submodules --sparse --progress -q --quiet -v --verbose --local -l --no-hardlinks --shared -s --dissociate -4 -6");

    private static bool Matches(string[] allowed, string key) =>
        allowed.Any(h => h.EndsWith('.') ? key.StartsWith(h, StringComparison.OrdinalIgnoreCase) : key.Equals(h, StringComparison.OrdinalIgnoreCase));

    private static readonly string[] HarmlessSettings = ["user.name", "user.email", "color.", "advice.", "core.quotepath", "commit.gpgsign"];

    private static readonly string[] WriteAllowed = ["user.name", "user.email", "color.", "advice.", "core.quotepath"];

    private static readonly string[] ReadOptions = ["--get", "--get-all", "--get-regexp", "--get-urlmatch", "--list", "-l"];

    private static readonly HashSet<string> Subcommands = GitSubcommands.Names;

    public bool OnlyReads => GitSubcommands.Reading.Contains(Subcommand);

    public static GitCommand Parse(ShellCall call)
    {
        var global = OptionReader.Read(call.Arguments, GlobalOptions, leadingOnly: true);
        if (global.Unknown.Count > 0) throw new UnclearException($"Die git-Option {global.Unknown[0]} ist nicht lesbar, schreibe sie ausgeschrieben");
        global.RejectRepeated("git", "-C", "-c");
        if (global.Has("--config-env")) throw new UnclearException("git --config-env ist nicht lesbar, benutze git -c user.name=x");
        CheckSettings(global.ValuesOf("-c"));
        if (global.Rest.Take(1).Concat(global.Options.Select(o => o.Value).OfType<ShellWord>()).Any(w => w.Glob)) throw new UnclearException("git braucht ausgeschriebene Namen ohne Platzhalter");

        var folder = call.Folder;
        var directories = global.ValuesOf("-C").ToList();
        foreach (var dir in directories)
        {
            if (dir.Dynamic || dir.Glob) throw new UnclearException("git -C braucht einen ausgeschriebenen Pfad");
            var resolved = ShellPath.Resolve(dir.Text, folder);
            folder = resolved.Hint is null ? resolved.Path : null;
        }

        if (global.Rest.Count == 0) return new GitCommand(call, string.Empty, new ParsedArgs(), folder, null, directories);
        if (global.Rest[0].Dynamic) throw new UnclearException("Der git-Befehl muss ausgeschrieben sein");
        var subcommand = global.Rest[0].Text;
        if (!Subcommands.Contains(subcommand)) throw new UnclearException($"git {subcommand} ist kein bekannter git-Befehl, schreibe den echten Befehl ohne Alias");
        var rest = global.Rest.Skip(1).ToList();
        if (GitSubcommands.Unreadable(subcommand, rest) is { } reason) throw new UnclearException($"git {subcommand}: {reason}");
        return subcommand switch
        {
            "push" => PushOf(call, subcommand, rest, folder, directories),
            "config" => ConfigOf(call, subcommand, rest, folder, directories),
            "clone" => CloneOf(call, subcommand, rest, folder, directories),
            _ => new GitCommand(call, subcommand, OptionReader.Read(rest, OptionSet.Loose(string.Empty)), folder, null, directories),
        };
    }

    private static GitCommand PushOf(ShellCall call, string subcommand, List<ShellWord> rest, string? folder, List<ShellWord> directories)
    {
        var args = OptionReader.Read(rest, GitPush.Options);
        args.RejectRepeated("git push", "-o", "--push-option");
        return new GitCommand(call, subcommand, args, folder, GitPush.Of(args), directories);
    }

    private static GitCommand ConfigOf(ShellCall call, string subcommand, List<ShellWord> rest, string? folder, List<ShellWord> directories)
    {
        var args = OptionReader.Read(rest, OptionSet.Loose("--file -f --blob --type"));
        var words = args.Positionals.ToList();
        var reads = args.Has(ReadOptions) || words.Count > 0 && words[0].Text is "get" or "list" || words.Count == 1 && args.Options.Count == 0 && words[0].Text is not "edit";
        if (!reads)
        {
            if (words.Count > 0 && words[0].Text == "set") words.RemoveAt(0);
            var allowed = args.Options.All(o => o.Name == "--local") && words.Count == 2 && words.All(w => !w.Dynamic && !w.Glob)
                          && Matches(WriteAllowed, words[0].Text);
            if (!allowed) throw new UnclearException("git config schreibt nur user.name, user.email, color.*, advice.* und core.quotepath, mit einem Schlüssel und einem Wert, zum Beispiel git config user.name x");
        }

        return new GitCommand(call, subcommand, args, folder, null, directories);
    }

    private static GitCommand CloneOf(ShellCall call, string subcommand, List<ShellWord> rest, string? folder, List<ShellWord> directories)
    {
        var args = OptionReader.Read(rest, CloneOptions);
        if (args.Unknown.Count > 0) throw new UnclearException($"Die Option {args.Unknown[0]} von git clone ist nicht lesbar");
        args.RejectRepeated("git clone", "-c", "--config", "--server-option");
        CheckSettings(args.ValuesOf("-c", "--config"));
        return new GitCommand(call, subcommand, args, folder, null, directories);
    }

    private static void CheckSettings(IEnumerable<ShellWord> settings)
    {
        foreach (var setting in settings)
        {
            var parts = setting.Text.Split('=', 2);
            var key = parts[0];
            if (!setting.Dynamic && key.Equals("core.editor", StringComparison.OrdinalIgnoreCase) && parts.Length == 2 && parts[1] == "true") continue;
            if (setting.Dynamic || !Matches(HarmlessSettings, key))
                throw new UnclearException($"git -c {key} ist nicht erlaubt, erlaubt sind user.name, user.email, color.*, advice.*, core.quotepath, commit.gpgsign und core.editor=true");
        }
    }
}
