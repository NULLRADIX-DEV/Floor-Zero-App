namespace FloorZero.Core.Guarding;

internal static class FileTargets
{
    private static readonly HashSet<string> GitReaders = GitSubcommands.LeavingFiles;

    public static void Collect(ShellFindings findings, PathCollector paths)
    {
        foreach (var call in findings.Calls)
        {
            if (call.Remote) continue;
            foreach (var output in call.Outputs) paths.Add(output, output.Text == "/dev/null" ? PathAccess.Read : PathAccess.Write, call.Folder);
            foreach (var input in call.Inputs) paths.Add(input, PathAccess.Read, call.Folder);
            if (call.Name.Length == 0) continue;
            var words = MessageWords.Without(call).ToList();
            if (call.Name == "cd")
            {
                if (call.Arguments.FirstOrDefault(a => !a.Text.StartsWith('-')) is { } target) paths.Add(target, PathAccess.Enter, call.Folder);
            }
            else if (call.Name == "export")
            {
                foreach (var word in words.Where(w => ForbiddenVariables.NameOf(w.Text) is not null))
                    paths.AddWords(new ShellWord(word.Text[(word.Text.IndexOf('=') + 1)..], word.Dynamic, word.Glob), PathAccess.Value, call.Folder);
            }
            else if (call.Git is { } git) FromGit(call, git, words, paths);
            else if (FileProgramTable.Find(call.Name) is { } program)
            {
                NoteResult(call, program, words, findings);
                if (!program.NamesOnly) FromProgram(call, program, words, paths, findings);
            }
            else if (call.Docker?.Contained is { } inner) FromContainer(call, inner, words, paths);
            else FromUnknown(words, call.Folder, PathAccess.Unknown, paths);
        }

        foreach (var value in findings.Prefixed) paths.AddWords(value.Word, PathAccess.Value, value.Folder);
        if (findings.Calls.Any(UsesVariables)) CollectValues(findings, paths);
    }

    private static void NoteResult(ShellCall call, FileProgram program, List<ShellWord> words, ShellFindings findings)
    {
        if (call.Name == "pwd" && call.Folder is not null) findings.Values.Add(new PathValue(new ShellWord(call.Folder), null));
        if (program.NamesOnly || call.Name is "realpath" or "readlink") findings.Values.AddRange(words.Where(w => program.NamesOnly || !w.Text.StartsWith('-')).Select(w => new PathValue(w, call.Folder)));
        if (call.Name == "dirname") NoteParents(call, words, findings);
    }

    private static void NoteParents(ShellCall call, List<ShellWord> words, ShellFindings findings)
    {
        var known = findings.Values.ToHashSet();
        foreach (var word in words.Distinct())
        {
            var named = word.Dynamic && !UsesPwd(word) && !word.Text.Contains("$(") && !word.Text.Contains('`');
            var parents = named ? ParentsOfKnown(Computed(word, findings), findings) : [new PathValue(Parent(word), call.Folder)];
            foreach (var parent in parents.Where(known.Add))
            {
                if (findings.Values.Count >= ShellLimits.MaxCalls)
                {
                    findings.Unclear.Add("Zu viele Werte für dirname, schreibe die Ordner aus");
                    return;
                }

                findings.Values.Add(parent);
            }
        }
    }

    private static IEnumerable<PathValue> ParentsOfKnown(bool climb, ShellFindings findings) =>
        findings.Values.Where(v => (!v.Word.Dynamic || UsesPwd(v.Word)) && (climb || !v.Word.Text.EndsWith("/..", StringComparison.Ordinal)))
            .Select(v => v with { Word = Parent(v.Word) }).ToList();

    private static bool UsesPwd(ShellWord word) => word.Text.Contains("$PWD");

    private static ShellWord Parent(ShellWord word) => word with { Text = word.Text + "/.." };

    private static bool Computed(ShellWord variable, ShellFindings findings) =>
        findings.Texts.Any(t => t.StartsWith(variable.Text.Trim('$', '{', '}') + "=$(", StringComparison.Ordinal));

    private static bool UsesVariables(ShellCall call) =>
        FileProgramTable.Find(call.Name)?.NamesOnly != true && (call.ExtraDynamic || call.Arguments.Concat(call.Outputs).Concat(call.Inputs).Any(w => w.Dynamic));

    private static void CollectValues(ShellFindings findings, PathCollector paths)
    {
        foreach (var value in findings.Values) paths.AddWords(value.Word, PathAccess.Unknown, value.Folder);
    }

    private static void FromGit(ShellCall call, GitCommand git, List<ShellWord> words, PathCollector paths)
    {
        foreach (var dir in git.Directories) paths.Add(dir, PathAccess.Enter, call.Folder);
        if (git.Subcommand == "clone")
        {
            if (git.Args.Positionals.FirstOrDefault() is { } source) paths.AddWords(source, PathAccess.Search, git.Folder);
            paths.Add(git.Args.Positionals.Skip(1).FirstOrDefault() ?? new ShellWord("."), PathAccess.Write, git.Folder);
            return;
        }

        if (git.Subcommand == "clean") paths.Add(new ShellWord("."), PathAccess.DeleteTree, git.Folder);
        var reads = GitReaders.Contains(git.Subcommand) && !words.Any(w => w.Text.StartsWith("--ou", StringComparison.Ordinal));
        FromUnknown(words, git.Folder, reads ? PathAccess.Read : PathAccess.Unknown, paths);
    }

    // A parent folder named inside a container is not the one of this machine
    private static void FromContainer(ShellCall call, ShellCall inner, List<ShellWord> words, PathCollector paths)
    {
        var local = words.Count - inner.Arguments.Count;
        FromUnknown(words[..local], call.Folder, PathAccess.Unknown, paths);
        FromUnknown(words[local..], call.Folder, PathAccess.Value, paths);
    }

    private static void FromUnknown(List<ShellWord> words, string? folder, PathAccess access, PathCollector paths)
    {
        foreach (var word in words)
        {
            if (word.Text.StartsWith('-') && word.Text.IndexOfAny(['=', ':', ',']) < 0) continue;
            paths.AddWords(word, access, folder);
        }
    }

    private static void FromProgram(ShellCall call, FileProgram program, List<ShellWord> words, PathCollector paths, ShellFindings findings)
    {
        var folder = call.Folder;
        var parsed = OptionReader.Read(program.Reach == Reach.Archives ? Tar.Normalize(words) : words, program.Options);
        var recursive = program.AlwaysRecursive || parsed.Has(program.RecursiveOptions);
        if (call.ExtraDynamic && !call.Below && Unreadable(program, parsed, words))
        {
            findings.Unclear.Add(program.Reach == Reach.Removes
                ? "rm nach xargs ist nicht lesbar, benutze find ... -delete oder schreibe die Pfade aus"
                : program.Reach == Reach.Edits
                    ? $"{call.Name} -i nach xargs ist nicht lesbar, benutze find src -exec {call.Name} -i ... {{}} + oder schreibe die Pfade aus"
                    : $"{call.Name} nach xargs oder find -exec ist nicht lesbar, schreibe die Pfade aus");
        }

        foreach (var file in parsed.ValuesOf(program.OutputOptions)) paths.Add(file, PathAccess.Write, folder);
        foreach (var file in parsed.ValuesOf(program.InputOptions)) paths.Add(file, PathAccess.Read, folder);
        foreach (var option in parsed.Options.Where(o => o.Extra is not null)) paths.Add(option.Extra!, PathAccess.Read, folder);
        foreach (var value in parsed.ValuesOf(program.AtFileOptions))
        {
            if (AtFile(value.Text) is { } file) paths.AddWords(new ShellWord(file, value.Dynamic), PathAccess.Read, folder);
        }
        var positionals = parsed.Positionals;
        switch (program.Reach)
        {
            case Reach.Reads:
                foreach (var word in positionals) paths.Add(word, recursive ? PathAccess.Search : PathAccess.Read, folder);
                if (program.Lists && recursive && positionals.Count == 0) paths.Add(new ShellWord("."), PathAccess.Search, folder);
                break;
            case Reach.Filters:
                foreach (var word in positionals.Take(1)) paths.Add(word, PathAccess.Read, folder);
                foreach (var word in positionals.Skip(1)) paths.Add(word, Widen(call, PathAccess.Write), folder);
                break;
            case Reach.Searches:
                var hasPattern = parsed.Has("-e", "-f", "--regexp", "--file", "--files");
                var targets = positionals.Skip(hasPattern ? 0 : 1).ToList();
                var searches = recursive || parsed.ValueOf("-d", "--directories")?.Text == "recurse";
                foreach (var word in targets) paths.Add(word, searches ? PathAccess.Search : PathAccess.Read, folder);
                if (targets.Count == 0 && searches) paths.Add(new ShellWord("."), PathAccess.Search, folder);
                break;
            case Reach.Writes:
                foreach (var word in positionals) paths.Add(word, Widen(call, PathAccess.Write), folder);
                break;
            case Reach.Displaces:
                foreach (var word in positionals) paths.Add(word, PathAccess.Displace, folder);
                break;
            case Reach.Removes:
                foreach (var word in positionals) paths.Add(word, recursive || call.Below ? PathAccess.DeleteTree : PathAccess.Write, folder);
                if (call.ExtraDynamic && !call.Below && recursive) paths.Paths.Add(new TouchedPath(string.Empty, PathAccess.DeleteTree, Dynamic: true));
                break;
            case Reach.ChangesAfterFirst:
                foreach (var word in positionals.Skip(1)) paths.Add(word, recursive ? PathAccess.Displace : Widen(call, PathAccess.Write), folder);
                break;
            case Reach.CopiesTo or Reach.MovesTo:
                Copies(call, program, parsed, paths);
                break;
            case Reach.Edits:
                var script = parsed.Has(program.ScriptOptions);
                var inPlace = program.InPlace?.Invoke(words) == true;
                foreach (var word in positionals.Skip(script ? 0 : 1)) paths.Add(word, inPlace ? Widen(call, PathAccess.Write) : call.Below ? PathAccess.Search : PathAccess.Read, folder);
                break;
            case Reach.Downloads:
                if ((program.CurrentWhen.Length == 0 || parsed.Has(program.CurrentWhen.Split(' '))) && !parsed.Has(program.CurrentUnless.Split(' ')) && folder is not null)
                    paths.Add(new ShellWord("."), PathAccess.Write, folder);
                break;
            case Reach.Archives:
                Tar.Collect(call, parsed, paths);
                break;
            case Reach.Extracts:
                if (!parsed.Has("-d") && folder is not null) paths.Add(new ShellWord("."), PathAccess.Write, folder);
                foreach (var word in positionals.Take(1)) paths.Add(word, PathAccess.Read, folder);
                break;
            case Reach.Finds:
                Find(call, paths);
                break;
            case Reach.Devices:
                foreach (var word in words.Where(w => w.Text.StartsWith("of=", StringComparison.Ordinal))) paths.Add(new ShellWord(word.Text[3..], word.Dynamic), PathAccess.Write, folder);
                foreach (var word in words.Where(w => w.Text.StartsWith("if=", StringComparison.Ordinal))) paths.Add(new ShellWord(word.Text[3..], word.Dynamic), PathAccess.Read, folder);
                break;
        }
    }

    private static string? AtFile(string value)
    {
        var at = value.StartsWith('@') ? 1 : value.IndexOf("=@", StringComparison.Ordinal) is var eq and >= 0 ? eq + 2 : value.IndexOf("=<", StringComparison.Ordinal) is var lt and >= 0 ? lt + 2 : -1;
        if (at < 0) at = UrlencodedFile(value);
        if (at < 0) return null;
        var end = value.IndexOf(';', at);
        return (end < 0 ? value[at..] : value[at..end]).Trim('"', '\'');
    }

    private static int UrlencodedFile(string value)
    {
        var at = value.IndexOf('@');
        return at > 0 && value.IndexOf('=') < 0 ? at + 1 : -1;
    }

    private static bool Unreadable(FileProgram program, ParsedArgs parsed, List<ShellWord> words) =>
        program.Reach switch
        {
            Reach.Removes => !parsed.Has(program.RecursiveOptions),
            Reach.Edits => program.InPlace?.Invoke(words) == true,
            _ => program.WritesTargets,
        };

    private static PathAccess Widen(ShellCall call, PathAccess access) => call.Below && access == PathAccess.Write ? PathAccess.Displace : access;

    private static void Copies(ShellCall call, FileProgram program, ParsedArgs parsed, PathCollector paths)
    {
        var folder = call.Folder;
        var positionals = parsed.Positionals;
        var hasTarget = parsed.Has(program.OutputOptions);
        var moves = program.Reach == Reach.MovesTo;
        var recursive = parsed.Has(program.RecursiveOptions);
        var removes = program.Prunes.Length > 0 && parsed.Options.Any(o => o.Name.StartsWith(program.Prunes, StringComparison.Ordinal));
        for (var i = 0; i < positionals.Count; i++)
        {
            var target = !hasTarget && i == positionals.Count - 1 && positionals.Count > 0;
            var access = target
                ? removes ? PathAccess.DeleteTree : Widen(call, PathAccess.Write)
                : moves ? PathAccess.Displace : recursive || call.Below ? PathAccess.Search : PathAccess.Read;
            paths.Add(positionals[i], access, folder);
        }
    }

    private static void Find(ShellCall call, PathCollector paths)
    {
        var starts = call.Arguments.TakeWhile(a => !a.Text.StartsWith('-') && a.Text is not ("(" or "!")).ToList();
        if (starts.Count == 0) starts.Add(new ShellWord("."));
        var deletes = call.Arguments.Any(a => a.Text == "-delete");
        foreach (var start in starts)
        {
            paths.Add(start, PathAccess.Search, call.Folder);
            if (deletes) paths.Add(start, PathAccess.DeleteTree, call.Folder);
        }
    }
}
