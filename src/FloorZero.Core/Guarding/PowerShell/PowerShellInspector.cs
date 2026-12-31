using System.Text.RegularExpressions;
using FloorZero.Core.Guarding.Rules;

namespace FloorZero.Core.Guarding;

internal static partial class PowerShellInspector
{
    // Each is read and bound, more would take too long
    private const int MaxFiles = 200;

    private static readonly string[] Runnable = [".ps1", ".cmd", ".bat", ".exe", ".com"];

    private static readonly HashSet<string> Strict = [.. ShellExpander.Judged, "stripe", "restic", "borg", ClipsRule.OwnProgram];

    public static PowerShellUse? Inspect(PowerShellReading? reading, string text, string? folder, ShellFindings findings)
    {
        findings.Texts.Add(text);
        if (reading is null)
        {
            findings.Unclear.Add("PowerShell wird nicht gelesen, benutze das Bash-Werkzeug");
            return null;
        }

        findings.Unclear.AddRange(reading.Unclear);
        IReadOnlyCollection<string> unread = reading.EachTime.Count > 0 ? NoteUnread(text, findings) : [];
        new ShellParser(findings, new ShellExpander(findings)).Parse(reading.Tokens, new ShellState { Folders = [folder] }, 0);

        List<string> eachTime = [.. reading.EachTime, .. reading.NoKind];
        List<StandingKind> kinds = [.. reading.Kinds.Distinct().Select(name => new StandingKind(name))];
        var files = Files(findings);
        foreach (var file in files)
        {
            var name = OperatingSystem.IsWindows() ? file.Path.ToLowerInvariant() : file.Path;
            if (name.Length > StandingKind.MaxName) eachTime.Add("Der Pfad der Datei ist zu lang für eine dauerhafte Erlaubnis");
            else kinds.Add(new StandingKind(name, file.ContentHash));
        }

        // What is asked each time has no kind, the files it names still belong to the question
        List<string> running = [.. files.Select(file => file.Path)];
        var named = eachTime.Count > 0 ? NamedScripts.Find(text, reading.Tokens, Folders(folder, findings)) : new NamedFiles([], [], [], false, false);
        AddNamed(named, folder, files, findings);
        // What the question cannot show in full never stands
        if (files.Count > ApprovalSummary.ShownFiles)
            eachTime.Add($"Claude möchte einen Befehl mit {files.Count} Dateien ausführen.\nDie Frage zeigt nur die ersten {ApprovalSummary.ShownFiles}.");
        return new PowerShellUse(kinds, eachTime, files, named.Unseen, [.. running, .. named.Running], named.StartsCode, unread);
    }

    private static List<string?> Folders(string? folder, ShellFindings findings) =>
        findings.Calls.Select(call => call.Folder).Prepend(folder).Distinct().ToList();

    private static void AddNamed(NamedFiles named, string? folder, List<CalledFile> files, ShellFindings findings)
    {
        if (named.TooLong) findings.Unclear.Add("Ein Dateiname ist zu lang");
        if (named.TooMany) findings.Unclear.Add("Der Befehl nennt zu viele Dateien, teile ihn auf");
        foreach (var path in named.Found.Except(files.Select(file => file.Path)).ToList())
        {
            // The rules judge the path like a value given to a program
            findings.Prefixed.Add(new PathValue(new ShellWord(path), folder));
            if (NamedScripts.IsSecret(path))
            {
                named.Unseen.Add(NamedScripts.Closed(path));
                continue;
            }

            try
            {
                Add(path, files, findings);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                named.Unseen.Add(NamedScripts.Unreadable(path));
            }
        }
    }

    public static string UnreadName(string name) => $"{name} steht in einem Befehl, der nicht sicher lesbar ist, schreibe {name} in einen eigenen Aufruf";

    // The words of the text, the rules that know the settings judge them too
    private static List<string> NoteUnread(string text, ShellFindings findings)
    {
        findings.Indirect = true;
        var words = Word().Matches(text.Replace("`", string.Empty)).Select(match => match.Groups[1].Value.ToLowerInvariant()).Distinct().ToList();
        if (words.FirstOrDefault(word => Strict.Contains(word) || SqlClients.IsClient(word)) is { } name)
            findings.Unclear.Add(UnreadName(name));
        return words;
    }

    private static List<CalledFile> Files(ShellFindings findings)
    {
        List<CalledFile> files = [];
        var called = findings.Calls.Where(c => !c.Remote && c.Program.IndexOfAny(['/', '\\']) >= 0).GroupBy(c => c.Program).ToList();
        foreach (var program in called)
        {
            var found = program.Select(c => ShellPath.Resolve(c.Program, c.Folder).Path).OfType<string>().Where(File.Exists).Distinct().ToList();
            if (found.Count == 0) findings.Unclear.Add($"Die Datei {program.Key} gibt es nicht");
            else if (!Runnable.Contains(Path.GetExtension(program.Key), StringComparer.OrdinalIgnoreCase))
                findings.Unclear.Add($"Rufe {program.Key} mit der Endung auf, erlaubt sind {string.Join(", ", Runnable)}");
            else
            {
                foreach (var path in found.Where(path => files.All(file => file.Path != path))) Add(path, files, findings);
            }
        }

        return files;
    }

    private static void Add(string path, List<CalledFile> files, ShellFindings findings)
    {
        if (files.Count >= MaxFiles || files.Sum(known => (long)(known.Script?.Length ?? 0)) > CalledFile.MaxBytes)
        {
            findings.Unclear.Add("Der Befehl nennt zu viele oder zu große Dateien, teile ihn auf");
            return;
        }

        try
        {
            var file = CalledFile.Read(path);
            files.Add(file);
            if (file.Script is null) return;
            findings.Texts.Add(file.Script);
            findings.Indirect = true;
        }
        catch (UnclearException e)
        {
            findings.Unclear.Add(e.Message);
        }
    }

    [GeneratedRegex(@"(?<![\w\\/.-])([\w-]+?)(?:\.exe|\.cmd)?(?![\w\\/.-])", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Word();
}
