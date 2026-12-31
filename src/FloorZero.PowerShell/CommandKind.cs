using System.Text.RegularExpressions;
using FloorZero.Core.Guarding;

namespace FloorZero.PowerShell;

internal static partial class CommandKind
{
    private const int MaxLength = 200;

    private static readonly HashSet<string> Groups =
    [
        "npm run", "pnpm run", "yarn run", "bun run", "npm exec", "docker compose", "docker volume", "docker image", "docker container",
        "docker network", "docker system", "podman volume", "podman system", "dotnet tool", "dotnet nuget", "dotnet ef",
        "npm x", "pnpm exec", "pnpm dlx", "yarn exec", "yarn dlx",
    ];

    // null: the command says too little to stand for later calls
    public static string? Of(string fullName, IReadOnlyList<ShellWord> words)
    {
        var program = ProgramName.Of(fullName);
        return Named(fullName, program, words) is { } kind && !HidesWhatRuns(program, words, kind) ? kind : null;
    }

    // Behind a helper only a named target of a runner may stand
    private static bool HidesWhatRuns(string program, IReadOnlyList<ShellWord> words, string kind)
    {
        if (PrefixPrograms.Find(program, words) is not { } helper) return false;
        var rtk = helper.Name == "rtk";
        if (!rtk && !helper.Package && helper.Name is not ("pnpm" or "yarn")) return true;
        var target = kind[(kind.LastIndexOf(' ') + 1)..];
        var version = target.IndexOf('@', 1);
        if (version > 0) target = target[..version];
        return AskedEachTime.Reason(target) is not null
               || rtk && (helper.Words!.Split(' ').Contains(target) || PrefixPrograms.Find(target, []) is not null);
    }

    private static string? Named(string fullName, string program, IReadOnlyList<ShellWord> words)
    {
        if (CmdletName().IsMatch(fullName) || FileProgramTable.Find(program) is not null || words.Count == 0) return Fits(program);
        if (words is [{ Dynamic: false } only] && only.Text.StartsWith('-')) return Fits($"{program} {only.Text.ToLowerInvariant()}");
        if (program == "git") words = OptionReader.Read(words, GitCommand.GlobalOptions, leadingOnly: true).Rest;
        if (program is "docker" or "podman") words = OptionReader.Read(words, DockerCommand.Global, leadingOnly: true).Rest;
        if (words.Count == 0 || !IsPlain(words[0])) return null;
        var kind = $"{program} {words[0].Text.ToLowerInvariant()}";
        if (words.Count == 1 || program != "gh" && !Groups.Contains(kind)) return Fits(kind);
        return IsPlain(words[1]) ? Fits($"{kind} {words[1].Text.ToLowerInvariant()}") : null;
    }

    public static bool IsCmdlet(string fullName) => CmdletName().IsMatch(fullName);

    private static bool IsPlain(ShellWord word) => !word.Dynamic && Plain().IsMatch(word.Text);

    private static string? Fits(string kind) => kind.Length <= MaxLength && kind.All(c => c is >= ' ' and <= '~') ? kind : null;

    [GeneratedRegex(@"^(add|approve|assert|backup|block|build|deploy|redo|checkpoint|close|compare|complete|compress|confirm|connect|convert|convertfrom|convertto|copy|debug|deny|disable|disconnect|dismount|edit|enable|enter|exit|expand|export|find|format|get|grant|group|hide|import|initialize|install|invoke|join|limit|lock|measure|merge|mount|move|new|open|optimize|out|ping|pop|protect|publish|push|read|receive|rename|repair|request|resize|resolve|restart|restore|resume|revoke|save|search|select|send|set|show|skip|split|start|step|stop|submit|suspend|switch|sync|test|trace|unblock|undo|unlock|unprotect|unpublish|unregister|update|use|wait|watch|write)-[a-z0-9]+$",
        RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex CmdletName();

    [GeneratedRegex(@"^[A-Za-z0-9][\w.:@/\-]*$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Plain();
}
