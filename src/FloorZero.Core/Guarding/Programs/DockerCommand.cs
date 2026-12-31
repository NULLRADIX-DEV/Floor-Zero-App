namespace FloorZero.Core.Guarding;

public sealed record DockerCommand(ShellCall Call, bool DeletesVolumes)
{
    private static readonly HashSet<string> Prunable = ["system", "image", "network", "builder", "buildx"];

    public bool Prunes { get; init; }

    internal static readonly OptionSet Global = OptionSet.Strict(
        "--context -c -H --host --config -l --log-level --tlscacert --tlscert --tlskey",
        "-D --debug --tls --tlsverify -v --version -h --help");

    internal static readonly OptionSet Compose = OptionSet.Strict(
        "-f --file -p --project-name --profile --env-file --project-directory --ansi --parallel",
        "--compatibility --dry-run --verbose");

    private static readonly OptionSet Run = OptionSet.Strict(
        "-e --env -u --user -w --workdir --env-file --detach-keys -v --volume -p --publish --name --network --entrypoint --mount -l --label -h --hostname --cpus -m --memory --platform --restart --add-host --cap-add --cap-drop --device --dns --ulimit --pull --gpus --shm-size --tmpfs --group-add --security-opt --pid --ipc --link --expose --stop-signal --stop-timeout --health-cmd --index",
        "-i -t -d --interactive --tty --detach --privileged --rm --init --read-only -q --quiet --no-TTY -T --no-deps --sig-proxy");

    private static readonly OptionSet Prune = OptionSet.Strict("--filter", "-a --all -f --force --volumes");

    private static readonly OptionSet Down = OptionSet.Strict("--rmi -t --timeout", "-v --volumes --remove-orphans --dry-run");

    private static readonly HashSet<string> Names = ["docker", "docker-compose", "podman", "podman-compose"];

    internal IReadOnlyList<ShellCall> Inner { get; init; } = [];

    internal static bool IsName(string name) => Names.Contains(name);

    // The program in the container, null when its words may start another container
    internal ShellCall? Contained => Inner is [var first, ..] && !first.Arguments.Select(a => ProgramName.Of(a.Text)).Prepend(first.Name).Any(IsName)
        ? first
        : null;

    internal static DockerCommand? Parse(ShellCall call, ShellFindings findings)
    {
        var global = OptionReader.Read(call.Arguments, Global, leadingOnly: true);
        if (global.Unknown.Count > 0)
        {
            findings.Unclear.Add($"Die docker-Option {global.Unknown[0]} ist nicht lesbar");
            return null;
        }

        var words = global.Rest;
        if (call.Name is "docker-compose" or "podman-compose") words = [new ShellWord("compose"), .. words];
        if (words.Count == 0) return null;
        if (words[0].Dynamic) findings.Unclear.Add("Der docker-Befehl muss ausgeschrieben sein");
        var inCompose = words[0].Text == "compose";
        var sub = words.Skip(1).ToList();
        if (inCompose)
        {
            var compose = OptionReader.Read(sub, Compose, leadingOnly: true);
            if (compose.Unknown.Count > 0) findings.Unclear.Add($"Die Option {compose.Unknown[0]} von docker compose ist nicht lesbar");
            sub = compose.Rest;
            words = [new ShellWord("compose"), .. sub];
        }
        else if (words[0].Text == "container" && sub.Count > 0)
        {
            words = sub;
            sub = words.Skip(1).ToList();
        }

        var command = Interpret(call, words, sub, inCompose, findings);
        findings.Docker.Add(command);
        return command;
    }

    private static DockerCommand Interpret(ShellCall call, List<ShellWord> words, List<ShellWord> sub, bool inCompose, ShellFindings findings)
    {
        var verb = (inCompose ? sub.FirstOrDefault()?.Text : words[0].Text) ?? string.Empty;
        var after = (inCompose ? sub : words).Skip(1).ToList();
        var deletes = verb switch
        {
            "volume" => after.FirstOrDefault()?.Text is "rm" or "remove" or "prune",
            "system" => after.FirstOrDefault()?.Text == "prune" && Reads(after.Skip(1), Prune, "docker system prune", findings).Has("--volumes"),
            "down" => inCompose && Reads(after, Down, "docker compose down", findings).Has("-v", "--volumes"),
            _ => false,
        };
        // "docker container prune" arrives without its first word
        var prunes = verb == "prune" || Prunable.Contains(verb) && after.FirstOrDefault()?.Text == "prune";
        var command = new DockerCommand(call, deletes) { Prunes = prunes };
        if (verb is not ("exec" or "run")) return command;
        var parsed = Reads(after, Run, $"docker {verb}", findings, leadingOnly: true);
        var plainRun = verb == "run" && !inCompose;
        var program = plainRun ? parsed.Rest.FirstOrDefault() : parsed.Rest.Skip(1).FirstOrDefault();
        if (plainRun && parsed.Rest.Count > 0 && parsed.Rest[0].Dynamic) findings.Unclear.Add("Das docker-Image muss ausgeschrieben sein");
        if (parsed.Rest.Count == 0) return command;
        var afterFirst = parsed.Rest.Skip(1).ToList();
        var inner = plainRun ? afterFirst : parsed.Rest.Skip(2).ToList();
        if (plainRun && program is not null) program = new ShellWord(ImageName(program.Text), program.Dynamic, program.Glob);
        var inside = Inside(parsed.ValuesOf("--entrypoint").LastOrDefault(), afterFirst, plainRun, call);
        if (program is null) return command with { Inner = inside };
        if (program.Dynamic || program.Glob)
        {
            findings.Unclear.Add("Der Programmname im Container muss ausgeschrieben sein");
            return command;
        }

        return command with { Inner = [InContainer(program.Text, inner, call), .. inside] };
    }

    private static List<ShellCall> Inside(ShellWord? entry, List<ShellWord> words, bool plainRun, ShellCall call)
    {
        if (entry is { Text.Length: > 0 }) words = [entry, .. words];
        else if (!plainRun || (words.Count < 2 && call.Input is null && call.Piped is null)) return [];
        if (words.Count == 0 || words[0].Dynamic || words[0].Glob || words[0].Text.StartsWith('-')) return [];
        return [InContainer(words[0].Text, words.Skip(1).ToList(), call)];
    }

    private static ShellCall InContainer(string program, List<ShellWord> arguments, ShellCall call) =>
        new(program, arguments) { Remote = true, Input = call.Input, Piped = call.Piped, FromFile = call.FromFile };

    private static ParsedArgs Reads(IEnumerable<ShellWord> args, OptionSet set, string program, ShellFindings findings, bool leadingOnly = false)
    {
        var parsed = OptionReader.Read(args.ToList(), set, leadingOnly);
        if (parsed.Unknown.Count > 0) findings.Unclear.Add($"Die Option {parsed.Unknown[0]} von {program} ist nicht lesbar");
        return parsed;
    }

    private static string ImageName(string image)
    {
        var name = image[(image.LastIndexOf('/') + 1)..];
        var cut = name.IndexOfAny([':', '@']);
        return cut < 0 ? name : name[..cut];
    }
}
