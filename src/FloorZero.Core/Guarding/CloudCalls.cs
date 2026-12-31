namespace FloorZero.Core.Guarding;

internal enum CloudEffect { Reads, Costs, Deletes }

// What a call against a cloud or a cluster does
internal static class CloudCalls
{
    private static readonly HashSet<string> Deleting = ["delete", "rm", "remove", "destroy", "terminate", "purge", "rb", "drop", "deregister", "uninstall"];
    private static readonly HashSet<string> Reading = ["list", "show", "describe", "get", "ls", "logs", "status", "help"];
    private static readonly HashSet<string> Changing =
        ["create", "start", "stop", "update", "set", "add", "attach", "detach", "deploy", "apply", "put", "cp", "mv", "sync", "restart", "resize", "scale", "launch", "new", "enable", "disable", "invoke", "send"];
    // Their local work
    private static readonly HashSet<string> Local = ["dev", "build", "synth", "local", "emulators"];
    private static readonly HashSet<string> GlobalValueOptions =
        ["--profile", "--region", "--output", "--endpoint-url", "--project", "--account", "--configuration", "--format", "--subscription", "-p", "-a", "--app", "-o", "-n", "--namespace", "--context", "--kubeconfig", "--cluster", "--user", "-s", "--server",
        "--kube-context", "--kube-token", "--kube-apiserver", "--as", "--as-group", "--token", "--request-timeout", "-v", "--v", "--cache-dir", "--burst-limit"];

    private static readonly HashSet<string> PlanReaders = ["plan", "show", "validate", "fmt", "init", "output", "version", "providers", "graph", "preview", "whoami", "logs", "about", "help"];
    private static readonly HashSet<string> HelmDeletes = ["uninstall", "un", "delete", "del"];
    private static readonly HashSet<string> ClusterCommands = new(
        ("get describe logs apply create delete drain exec rsh explain edit expose run set scale rollout port-forward proxy cp attach top label annotate patch " +
         "replace cordon uncordon taint config version cluster-info api-resources api-versions auth diff wait autoscale certificate debug events kustomize plugin " +
         "completion options help login logout project projects new-app new-project status rsync start-build whoami adm policy tag import-image new-build process").Split(' '));
    private static readonly HashSet<string> ChartCommands = new(
        "list ls install upgrade uninstall un delete del rollback template lint package repo search show status history get pull push dependency dep env version plugin registry create test verify completion help".Split(' '));

    public static CloudEffect Of(ShellCall call)
    {
        // --version alone tells, elsewhere it names a version
        if (call.Arguments.Count == 0 && call.Name != "vercel" || call.Arguments is [{ Text: "--version" }] || call.Arguments.Any(a => a.Text == "--help")) return CloudEffect.Reads;
        if (ElsewherePrograms.Clusters.Contains(call.Name)) return OfCluster(call);
        if (call.Name == ElsewherePrograms.Charts) return OfChart(call);
        var words = Commands(call);
        // Their shell is judged as a command the guard does not read
        if (call.Name is "fly" or "flyctl" && words is ["ssh", ..]) return CloudEffect.Reads;
        if (ElsewherePrograms.Cloud.Contains(call.Name)) return OfCloud(call.Name == "aws-cli" ? "aws" : call.Name, words);
        if (ElsewherePrograms.Machines.Contains(call.Name)) return words.Any(Deleting.Contains) ? CloudEffect.Deletes : CloudEffect.Reads;
        return ElsewherePrograms.Infrastructure.Contains(call.Name) ? OfPlan(call, words) : CloudEffect.Reads;
    }

    // kubectl, oc and helm may have any option in front: the first word they know is the command
    public static List<string> Command(ShellCall call)
    {
        var known = call.Name == ElsewherePrograms.Charts ? ChartCommands : ClusterCommands;
        return Commands(call).SkipWhile(word => !known.Contains(word)).ToList();
    }

    private static CloudEffect OfCluster(ShellCall call) => Command(call) switch
    {
        [] => CloudEffect.Costs,
        ["delete" or "drain", ..] => CloudEffect.Deletes,
        ["replace", ..] when call.Arguments.Any(a => a.Text == "--force") => CloudEffect.Deletes,
        _ => CloudEffect.Reads,
    };

    private static CloudEffect OfChart(ShellCall call) => Command(call) switch
    {
        [] => CloudEffect.Costs,
        [var verb, ..] => HelmDeletes.Contains(verb) ? CloudEffect.Deletes : CloudEffect.Reads,
    };

    // The words that name the command, up to the first option that is not a general one
    public static List<string> Commands(ShellCall call)
    {
        List<string> words = [];
        for (var i = 0; i < call.Arguments.Count; i++)
        {
            var text = call.Arguments[i].Text;
            if (!text.StartsWith('-')) words.Add(text);
            else if (GlobalValueOptions.Contains(text)) i++;
            else if (words.Count > 0 && !text.Contains('=')) break;
        }

        return words;
    }

    private static CloudEffect OfCloud(string program, List<string> words)
    {
        // aws names a service and its operation, az ends with the verb, the others may name things behind it
        List<string> named = program switch
        {
            "aws" => words.Skip(1).Take(1).ToList(),
            "az" => words.TakeLast(1).ToList(),
            _ => words,
        };
        if (program == "aws" && words is ["help"]) return CloudEffect.Reads;
        var verbs = named.SelectMany(word => word.Split(':')).Select(part => part.Split('-')[0].ToLowerInvariant()).ToList();
        if (verbs.Any(Deleting.Contains)) return CloudEffect.Deletes;
        if (words.Count > 0 && Local.Contains(words[0].Split(':')[0])) return CloudEffect.Reads;
        return !verbs.Any(Changing.Contains) && verbs.Any(Reading.Contains) ? CloudEffect.Reads : CloudEffect.Costs;
    }

    private static CloudEffect OfPlan(ShellCall call, List<string> words)
    {
        // terragrunt run-all stands in front of the command
        if (words is ["run-all", ..]) words = words[1..];
        if (words is ["destroy", ..] || words is ["state" or "stack" or "workspace", "rm" or "delete", ..]
            || call.Arguments.Any(a => a.Text is "-destroy" or "--destroy")) return CloudEffect.Deletes;
        return words is [] || PlanReaders.Contains(words[0])
               || words is ["state" or "stack" or "workspace" or "config", "list" or "ls" or "show" or "get", ..]
            ? CloudEffect.Reads
            : CloudEffect.Costs;
    }
}
