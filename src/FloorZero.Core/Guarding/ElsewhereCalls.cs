using System.Text.RegularExpressions;

namespace FloorZero.Core.Guarding;

// Calls that act on another machine or change a service
internal static partial class ElsewhereCalls
{
    private static readonly HashSet<string> PackageTools = ["npm", "pnpm", "yarn", "bun", "cargo", "poetry"];
    private static readonly HashSet<string> WebCmdlets = ["invoke-restmethod", "invoke-webrequest", "irm", "iwr"];
    private static readonly HashSet<string> DockerReaders = ["ps", "logs", "images", "inspect", "version", "info", "top", "stats", "port", "diff"];
    private static readonly HashSet<string> DockerGroups = ["container", "image", "volume", "network", "context"];
    private static readonly HashSet<string> ComposeReaders = ["ps", "logs", "config", "images", "version"];
    private static readonly string[] DataOptions = ["-d", "--data", "--data-raw", "--data-binary", "--data-ascii", "--data-urlencode", "--json"];

    // Options that send a request somewhere else than its address says, or read more addresses from a file
    private static readonly string[] Detours = ["-x", "--proxy", "--connect-to", "--resolve", "--unix-socket", "-K", "--config", "-e", "--execute", "-i", "--input-file"];

    public static bool Reaches(ShellCall call) =>
        call.Remote
        || ElsewherePrograms.All.Contains(call.Name)
        || SqlClients.IsClient(call.Name)
        || Publishes(call)
        || call.Name == "rsync" && call.Arguments.Any(a => a.Text.Contains("://", StringComparison.Ordinal) || ShellPath.ScpLike(a.Text))
        || DockerCommand.IsName(call.Name) && !ReadsDocker(call)
        || call.Name is "curl" or "wget" && SendsAway(call)
        || WebCmdlets.Contains(call.Name) && SendsAwayByCmdlet(call);

    // PowerShell that hands these on shows no call, only the words
    public static bool Named(ToolActions actions) => actions.PowerShell is not null && actions.Texts.Any(RemoteCmdlet().IsMatch);

    private static bool Publishes(ShellCall call)
    {
        var words = call.Arguments.Select(a => a.Text).ToList();
        if (PackageTools.Contains(call.Name)) return words.Contains("publish") || words.Contains("unpublish");
        if (call.Name == "dotnet") return words.Contains("nuget") && (words.Contains("push") || words.Contains("delete"));
        return call.Name switch { "nuget" or "gem" => words.Contains("push"), "twine" => words.Contains("upload"), _ => false };
    }

    private static bool ReadsDocker(ShellCall call)
    {
        var words = call.Arguments.ToList();
        if (call.Name is "docker" or "podman")
        {
            var global = OptionReader.Read(words, DockerCommand.Global, leadingOnly: true);
            if (global.Unknown.Count > 0 || global.Has("-H", "--host", "-c", "--context")) return false;
            words = global.Rest;
            if (words is [{ Text: "compose" }, ..]) words = words.Skip(1).ToList();
            else return words.Select(w => w.Text).ToList() switch
            {
                [] => true,
                [var group, var verb, ..] when DockerGroups.Contains(group) => verb is "ls" or "inspect" || group == "container" && DockerReaders.Contains(verb),
                [var verb, ..] => DockerReaders.Contains(verb),
            };
        }

        var compose = OptionReader.Read(words, DockerCommand.Compose, leadingOnly: true);
        return compose.Unknown.Count == 0 && (compose.Rest is [] || ComposeReaders.Contains(compose.Rest[0].Text));
    }

    private static bool SendsAway(ShellCall call)
    {
        var args = OptionReader.Read(call.Arguments, FileProgramTable.Find(call.Name)!.Options);
        var method = args.ValueOf("-X", "--request", "--method")?.Text;
        // -G turns data into the query of a reading request
        var reads = method is null ? !StrictPrograms.HasBody(args) || args.Has("-G", "--get") && StrictPrograms.OnlyBody(args, DataOptions) : IsReading(method);
        if (reads && !args.Has("-K", "--config")) return false;
        var addresses = args.Positionals.Concat(args.ValuesOf("--url")).ToList();
        return args.Has(Detours) || addresses.Count == 0 || !addresses.All(a => IsLocal(a.Text));
    }

    private static bool SendsAwayByCmdlet(ShellCall call)
    {
        var words = call.Arguments.Select(a => a.Text).ToList();
        var options = words.Index().Where(w => w.Item.StartsWith('-')).Select(w =>
        {
            var parts = w.Item.Split(':', 2);
            return (Name: parts[0].ToLowerInvariant(), Value: parts.Length == 2 ? parts[1] : words.ElementAtOrDefault(w.Index + 1) ?? string.Empty);
        }).ToList();
        var sends = options.Any(o => o.Name is "-body" or "-infile" or "-form" || o.Name.StartsWith("-me", StringComparison.Ordinal) && !IsReading(o.Value)
                                     || o.Name == "-custommethod");
        if (!sends) return false;
        var addresses = words.Where(w => w.Contains("://", StringComparison.Ordinal)).Concat(options.Where(o => o.Name == "-uri").Select(o => o.Value)).ToList();
        return options.Any(o => o.Name == "-proxy") || addresses.Count == 0 || !addresses.All(IsLocal);
    }

    private static bool IsReading(string method) =>
        method.Equals("GET", StringComparison.OrdinalIgnoreCase) || method.Equals("HEAD", StringComparison.OrdinalIgnoreCase);

    private static bool IsLocal(string address) => LocalAddress().IsMatch(address);

    [GeneratedRegex(@"^(?:https?://)?(?:localhost|127\.0\.0\.1|\[::1\])(?::[^/?#@\\]*)?(?:[/?#][^\\]*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex LocalAddress();

    [GeneratedRegex(@"(?<![\w-])(?:enter-pssession|new-pssession|invoke-command|icm|etsn|nsn|invoke-cimmethod|invoke-wmimethod|register-scheduledtask|start-job|sajb)(?![\w-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex RemoteCmdlet();
}
