namespace FloorZero.Core.Guarding;

internal static class StrictPrograms
{
    private static readonly string[] ClaudePrefixes =
    [
        "--dangerously", "--allow-dangerously", "--permission", "--settings", "--allowed", "--disallowed", "--setting-sources",
    ];

    public const string CurlBodyOptions = "-d --data --data-raw --data-binary --data-ascii --data-urlencode --json -F --form --form-string -T --upload-file";

    public const string WgetBodyOptions = "--post-data --post-file --body-data --body-file";

    private static readonly string[] BodyOptions = [.. CurlBodyOptions.Split(' '), .. WgetBodyOptions.Split(' ')];

    private static bool WritesToGithubApi(ShellCall call, ShellFindings findings)
    {
        var parsed = OptionReader.Read(call.Arguments, FileProgramTable.Find(call.Name)!.Options);
        var method = parsed.ValueOf("-X", "--request", "--method")?.Text;
        var writes = method is not null && !method.Equals("GET", StringComparison.OrdinalIgnoreCase) && !method.Equals("HEAD", StringComparison.OrdinalIgnoreCase)
                     || HasBody(parsed);
        if (!writes) return false;
        var addresses = parsed.Positionals.Select(p => p.Text).Concat(parsed.ValuesOf("--url").Select(v => v.Text));
        var named = addresses.Any(IsApiAddress);
        var dynamic = parsed.Positionals.Concat(parsed.ValuesOf("--url")).Any(p => p.Dynamic);
        return named || dynamic && findings.Texts.Any(IsApiAddress);
    }

    internal static bool HasBody(ParsedArgs args) => args.Has(BodyOptions);

    // Whether the body comes from these options alone
    internal static bool OnlyBody(ParsedArgs args, string[] options) => !args.Has(BodyOptions.Except(options).ToArray());

    private static bool IsApiAddress(string text) => text.Contains("api.github.com", StringComparison.OrdinalIgnoreCase);

    public static void Inspect(ShellCall call, ShellFindings findings)
    {
        try
        {
            switch (call.Name)
            {
                case "git":
                    call.Git = GitCommand.Parse(call);
                    findings.Git.Add(call.Git);
                    break;
                case "gh":
                    call.Gh = GhCommand.Parse(call);
                    findings.Gh.Add(call.Gh);
                    if (call.Gh.Api?.Hint is { } hint) findings.Unclear.Add(hint);
                    break;
                case "curl" or "wget":
                    if (WritesToGithubApi(call, findings)) findings.Unclear.Add($"{call.Name} ändert nichts an api.github.com, benutze gh api oder einen gh-Befehl");
                    break;
                case var name when SqlClients.IsClient(name):
                    call.DropsSql = SqlClients.Drops(call, findings);
                    break;
                case "claude":
                    if (call.Arguments.Any(a => ClaudePrefixes.Any(p => a.Text.StartsWith(p, StringComparison.Ordinal)))) findings.ClaudeWeakened = true;
                    break;
            }
        }
        catch (UnclearException e)
        {
            findings.Unclear.Add(e.Message);
        }
    }
}
