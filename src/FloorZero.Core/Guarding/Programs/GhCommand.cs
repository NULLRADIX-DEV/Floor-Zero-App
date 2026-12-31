namespace FloorZero.Core.Guarding;

public sealed record GhCommand(ShellCall Call, string Group, string Verb, ParsedArgs Args, GhApi? Api)
{
    private static readonly HashSet<string> Groups = new(
        ("api auth browse cache codespace completion config copilot extension gist gpg-key issue label licenses org pr preview project release repo ruleset run search secret ssh-key status variable workflow attestation").Split(' '));

    private static readonly OptionSet General = OptionSet.Loose("-R --repo --match-head-commit --body -b --title -t --base -B --head -H -a --assignee -l --label -m --milestone -F --body-file --json -q --jq -L --limit --ref --branch -r --visibility --subject --env -e --org -o");

    public static GhCommand Parse(ShellCall call)
    {
        if (call.Arguments.Count == 0 || call.Arguments[0].Text is "--version" or "--help" or "-h") return new GhCommand(call, string.Empty, string.Empty, new ParsedArgs(), null);
        if (call.Arguments.Any(a => a.Glob)) throw new UnclearException("gh braucht ausgeschriebene Namen ohne Platzhalter");
        var group = call.Arguments[0];
        if (group.Dynamic || !Groups.Contains(group.Text)) throw new UnclearException($"gh {group.Text} ist kein bekannter gh-Befehl, schreibe den echten Befehl ohne Alias");
        var rest = call.Arguments.Skip(1).ToList();
        if (group.Text == "api") return new GhCommand(call, "api", string.Empty, new ParsedArgs(), GhApi.Parse(rest));
        var args = OptionReader.Read(rest, General);
        args.RejectRepeated("gh", "-a", "--assignee", "-l", "--label", "-r", "--reviewer", "--add-label", "--remove-label", "--add-assignee", "--remove-assignee", "--add-reviewer", "--remove-reviewer", "-F", "-f", "-H");
        var verb = args.Positionals.FirstOrDefault(p => !p.Dynamic)?.Text ?? string.Empty;
        return new GhCommand(call, group.Text, verb, args, null);
    }

    public bool Is(string group, params string[] verbs) => Group == group && (verbs.Length == 0 || verbs.Contains(Verb));
}
