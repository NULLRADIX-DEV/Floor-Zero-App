using System.Text.RegularExpressions;

namespace FloorZero.Core.Guarding;

// The program of the CEO, agents never start it
internal static partial class OwnProgram
{
    private const string Name = "floorzero";
    private const string Library = "floorzero.dll";
    private const string Project = "floorzero.host";

    private static readonly OptionSet Options = OptionSet.Loose(
        "--project -p -c --configuration -f --framework -r --runtime -o --output -v --verbosity -a --arch --os -t --target --launch-profile -e --environment");

    public static bool IsStarted(ToolActions actions) => ProgramStarts.Any(actions, call => Starts(call, actions.Texts), Mentions);

    private static bool Starts(ShellCall call, IReadOnlyList<string> texts) => call.Name switch
    {
        Name => true,
        "dotnet" => StartsByDotnet(call, texts),
        _ => ProgramStarts.Opens(call, Name),
    };

    private static bool StartsByDotnet(ShellCall call, IReadOnlyList<string> texts)
    {
        var arguments = call.Arguments.SkipWhile(a => a.Text is "-d" or "--diagnostics").ToList();
        if (arguments is not [var head, ..]) return false;
        var first = head.Text;
        var words = arguments.Select(a => a.Text).ToList();
        var rest = arguments.Skip(1).ToList();
        if (first == "run") return RunsHost(call, Read(rest), texts, positionals: false);
        if (first == "watch") return Read(rest) is var watch && watch.Positionals.FirstOrDefault()?.Text is not ("test" or "build") && RunsHost(call, watch, texts, positionals: false);
        if (first is "build" or "msbuild") return HasRunTarget(words) && RunsHost(call, Read(rest), texts, positionals: true);
        if (words is ["tool", "run", var tool, ..]) return ProgramName.Of(tool) == Name;
        if (first != "exec" && !first.StartsWith('-') && !first.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) return ProgramName.Of(first) == Name;
        return words.FirstOrDefault(w => w.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) is { } library && ProgramName.Of(library) == Library;
    }

    // Words behind -- belong to the started program
    private static ParsedArgs Read(List<ShellWord> words) => OptionReader.Read(
        words.TakeWhile(w => w.Text != "--").Select(w => w.Text.StartsWith("--project:", StringComparison.Ordinal) ? w with { Text = "--project=" + w.Text["--project:".Length..] } : w).ToList(),
        Options);

    private static bool RunsHost(ShellCall call, ParsedArgs args, IReadOnlyList<string> texts, bool positionals)
    {
        var projects = args.ValuesOf("--project", "-p").Select(v => v with { Text = v.Text.TrimStart(':') }).Where(v => !v.Text.Contains('=')).ToList();
        if (positionals) projects.AddRange(args.Positionals.Where(w => !Switch().IsMatch(w.Text)).Take(1));
        if (projects.Count == 0 && call.Folder is not null) projects.Add(new ShellWord(call.Folder));
        if (projects.Any(project => IsHost(project.Text, call.Folder))) return true;
        // A project that only shows at run time counts when the command names the host
        return (call.ExtraDynamic || projects.Any(p => p.Dynamic)) && texts.Any(t => t.Contains(Project, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsHost(string project, string? folder) =>
        (ShellPath.Resolve(project, folder).Path ?? project).Split('/', '\\')
        .Any(part => part.Equals(Project, StringComparison.OrdinalIgnoreCase) || part.Equals(Project + ".csproj", StringComparison.OrdinalIgnoreCase));

    private static bool HasRunTarget(List<string> words) => words.Index().Any(word =>
        Target().Match(word.Item) is { Success: true } target
        && (target.Groups["list"].Success ? target.Groups["list"].Value : words.ElementAtOrDefault(word.Index + 1) ?? string.Empty)
        .Split(';', ',').Contains("Run", StringComparer.OrdinalIgnoreCase));

    private static bool Mentions(string text) =>
        Word().IsMatch(text) || DotnetRun().IsMatch(text) && text.Contains(Project, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"^(?:--|-|/)t(?:arget)?(?::(?<list>.*))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Target();

    [GeneratedRegex(@"^/[a-z]+:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Switch();

    [GeneratedRegex(@"\bdotnet(?:\.exe)?\b[^;&|\n]*\b(?:run|watch)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex DotnetRun();

    [GeneratedRegex(@"(?<![\w.-])floorzero\.(?:exe|dll)(?![\w-])|(?<![\w.\\/-])floorzero(?![\w.\\/-])|(?<=[\\/])floorzero(?=[\s""'])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Word();
}
