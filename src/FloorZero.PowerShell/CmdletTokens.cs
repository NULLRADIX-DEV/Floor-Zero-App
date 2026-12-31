using System.Management.Automation.Language;
using FloorZero.Core.Guarding;

namespace FloorZero.PowerShell;

// A bound cmdlet as the Unix program the rules already know
internal sealed class CmdletTokens(ReadingNotes notes, WordReader words, PipelineSource source)
{
    private static readonly string[] Links = ["symboliclink", "junction", "hardlink"];
    private static readonly string[] NamePartOnly = ["Leaf", "LeafBase", "Extension", "Qualifier"];

    public List<ShellToken> Of(CommandAst command, Cmdlet cmdlet, CmdletBinding binding)
    {
        List<ShellToken> dropped = [], paths = [], options = [], filters = [];
        var unix = cmdlet.Unix is "echo" or "dirname" && binding.Has("Resolve") ? "ls" : cmdlet.Unix;
        if (unix == "dirname" && NamePartOnly.Any(binding.Has)) unix = "echo";
        foreach (var parameter in cmdlet.Parameters.Concat(CmdletTable.Common).Where(binding.Values.ContainsKey))
        {
            var values = binding.Values[parameter].SelectMany(words.Read).ToList();
            if (parameter.Role == Role.Switch || parameter.Option == "-R")
            {
                if (parameter.Option is { } flag) options.Add(Tokens.Word(flag));
                dropped.AddRange(values);
            }
            else if (parameter.Option is { } option)
            {
                var named = parameter.Name.EndsWith("File", StringComparison.Ordinal) || parameter.Name.EndsWith("Path", StringComparison.Ordinal);
                options.AddRange(values.SelectMany(value => new[] { Tokens.Word(option), named ? Path(value) : value }));
            }
            else if (parameter.Role is Role.Word or Role.Target) paths.AddRange(values);
            else if (parameter.Role == Role.Filter) filters.AddRange(values);
            else dropped.AddRange(values);
        }

        var files = unix is not (null or "echo" or "curl" or "pwd") || cmdlet.Has(Trait.JoinsPaths);
        var pipeline = (PipelineAst)command.Parent;
        var piped = pipeline.PipelineElements[0] != command;
        var bound = binding.Values.Keys.Any(p => p.Role == Role.Word);
        if (cmdlet.Has(Trait.FromPipe) && piped && !bound) paths.InsertRange(0, source.For(pipeline, command));
        if (files) paths = [.. paths.Select(Path)];
        source.Note(cmdlet, binding, paths);
        if (filters.Any(filter => filter.Text.IndexOfAny(['/', '\\']) >= 0)) notes.Unclear.Add("Ein Filter ist nur ein Name, schreibe den Ordner als Pfad");
        List<ShellToken> open = [.. filters.Where(filter => filter.Dynamic)];

        dropped = [.. dropped.Where(word => word.Substitutions is not null)];
        if (cmdlet.Has(Trait.ReturnsPaths)) dropped.AddRange(Returned(paths, cmdlet.Has(Trait.TellsFolder)));
        List<ShellToken> before = dropped.Count == 0 ? [] : [Tokens.Word("echo"), .. dropped, Tokens.Pipe];
        if (unix is null) return [.. before, Tokens.Word("echo")];
        if (cmdlet.Has(Trait.MakesEntry)) return [.. before, .. NewItem(binding, paths)];
        if (unix == "rm") options.Add(Tokens.Word("-r"));
        if (unix is "cp" or "mv" && !binding.Values.Keys.Any(p => p.Role == Role.Target)) paths.Add(Tokens.Word("."));
        if (cmdlet.Has(Trait.Renames) && paths.Count > 1) paths[^1] = Beside(paths[0], paths[^1]);
        // What an unknown filter names counts like a path
        return [.. before, Tokens.Word(unix), .. options, .. open, .. paths];
    }

    // Later commands may work with what comes back, so the rules learn where that can be
    private static IEnumerable<ShellToken> Returned(List<ShellToken> paths, bool tellsFolder)
    {
        var listed = paths.Count == 0 ? [Tokens.Word(".")] : paths.Where(path => path.Substitutions is null);
        return listed.SelectMany(path => (tellsFolder ? Folder(path) : []).Append(path).Append(PipelineSource.Below(path)));
    }

    // One named item also tells its folder, as DirectoryName does
    private static IEnumerable<ShellToken> Folder(ShellToken path)
    {
        var cut = path.Text.LastIndexOfAny(['\\', '/']);
        return cut >= 0 && cut < path.Text.Length - 1 ? [path with { Text = path.Text[..(cut + 1)] }] : [];
    }

    // The new name counts from the folder of the renamed item
    private static ShellToken Beside(ShellToken item, ShellToken name) =>
        name with { Text = $"{item.Text}\\..\\{name.Text}", Dynamic = item.Dynamic || name.Dynamic };

    private ShellToken Path(ShellToken word) => CmdletPath.Of(word, words);

    private List<ShellToken> NewItem(CmdletBinding binding, List<ShellToken> paths)
    {
        var names = binding.Of("Name").SelectMany(words.Read).ToList();
        List<ShellToken> targets = names.Count == 0
            ? paths
            : [.. (paths.Count == 0 ? [Tokens.Word(".")] : paths).SelectMany(path => names.Select(name =>
                path with { Text = $"{path.Text}/{name.Text}", Dynamic = path.Dynamic || name.Dynamic }))];
        var type = !binding.Has("ItemType") ? "file"
            : binding.Of("ItemType") is [StringConstantExpressionAst only] ? only.Value.ToLowerInvariant() : null;
        if (type is "file" or "directory") return [Tokens.Word("touch"), .. targets];
        var linked = binding.Of("Value").SelectMany(words.Read).ToList();
        if (Links.Contains(type) && linked.Count > 0) return [Tokens.Word("ln"), .. linked, .. targets];
        notes.EachTime.Add("Die Art des neuen Eintrags ist nicht bekannt");
        return [Tokens.Word("touch"), .. targets];
    }
}
