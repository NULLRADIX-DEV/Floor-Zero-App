namespace FloorZero.Core.Guarding;

internal static class MessageWords
{
    private static readonly HashSet<string> Options = ["-m", "--message", "--body", "--title", "--notes", "--subject", "--description"];
    private static readonly HashSet<string> GhOptions = ["-b", "-t", "-n"];
    private static readonly HashSet<string> GitCommands = ["commit", "tag", "merge", "stash", "notes", "revert"];
    private static readonly HashSet<string> GhGroups = ["pr", "issue", "release", "gist", "discussion"];

    public static IEnumerable<ShellWord> Without(ShellCall call)
    {
        var subcommand = call.Name switch
        {
            "git" => call.Git?.Subcommand,
            "gh" => call.Gh?.Group,
            _ => null,
        };

        var applies = call.Name == "git" && subcommand is not null && GitCommands.Contains(subcommand) || call.Name == "gh" && subcommand is not null && GhGroups.Contains(subcommand);
        var skip = false;
        var ended = false;
        foreach (var word in call.Arguments)
        {
            if (skip)
            {
                skip = false;
                continue;
            }

            var text = word.Text;
            ended |= text == "--";
            if (!applies || ended)
            {
                yield return word;
                continue;
            }

            var name = text.Contains('=') && text.StartsWith("--", StringComparison.Ordinal) ? text[..text.IndexOf('=')] : text;
            if (Options.Contains(name) || call.Name == "gh" && GhOptions.Contains(name))
            {
                skip = !text.Contains('=');
                continue;
            }

            if (call.Name == "git" && text.Length > 2 && text[0] == '-' && text[1] != '-' && text[^1] == 'm' && !text.Contains('='))
            {
                skip = true;
                continue;
            }

            yield return word;
        }
    }
}
