using FloorZero.Core.Text;

namespace FloorZero.Core.Guarding;

// The question to the CEO: what Claude wants, the call, and what every file in it holds
public static class ApprovalSummary
{
    // What follows these is for the CEO only
    public const string FilesMark = "Dateien, die dabei laufen:";
    public const string NamedMark = "Dateien, die der Befehl nennt:";

    internal const int ShownFiles = 10;

    private const int ContentRoom = 20_000;
    private const string Blind = "Der Wächter kann nicht prüfen, was darin passiert. Sie könnte löschen, Geld ausgeben, gesperrte Ordner lesen oder etwas veröffentlichen. Lies den Inhalt, bevor du zustimmst.";
    private const string NoFile = "Der Wächter hat keine Datei gefunden, die dieser Befehl startet. Falls es eine gibt, hat niemand ihren Inhalt gesehen.";

    public static string? Of(ToolRequest request, GuardScope scope, GuardDecision decision)
    {
        var actions = ToolInspector.Inspect(request);
        var use = actions.PowerShell;
        if (CallSummary.Of(request, string.Join('\n', Heading(decision, use))) is not { } summary) return null;
        if (use is null) return VisibleText.Of(summary);

        var room = ContentRoom / Math.Clamp(use.Files.Count(file => file.Script is not null), 1, ShownFiles);
        List<(bool Runs, string Text)> blocks =
        [
            .. use.Files.OrderByDescending(file => use.Running.Contains(file.Path)).Take(ShownFiles)
                .Select(file => (use.Running.Contains(file.Path), Describe(file, WritableAreas.InWorkAreas(file.Path, scope, actions.Links), room))),
            .. use.Unseen.Take(Math.Max(0, ShownFiles - use.Files.Count))
                .Select(file => (false, $"Datei: {VisibleText.Of(file.Name)}\n{file.Why}. Was dort beim Start liegt, hat niemand gesehen.")),
        ];
        List<string> parts = [VisibleText.Of(summary)];
        foreach (var (mark, runs) in new[] { (FilesMark, true), (NamedMark, false) })
        {
            var section = blocks.Where(block => block.Runs == runs).Select(block => block.Text).ToList();
            if (section.Count > 0) parts.AddRange([mark, .. section]);
        }

        var more = use.Files.Count + use.Unseen.Count - blocks.Count;
        if (more > 0) parts.Add($"... und {more} weitere Dateien, die hier nicht gezeigt werden. Auch ihr Inhalt zählt: ändert er sich, wird neu gefragt.");
        return string.Join("\n\n", parts);
    }

    private static IEnumerable<string> Heading(GuardDecision decision, PowerShellUse? use)
    {
        if (use is null) return [decision.Reason];
        List<string> lines = [];
        var running = use.Files.Where(file => use.Running.Contains(file.Path)).ToList();
        if (decision.Rule != "powershell") lines.Add(decision.Reason);
        else if (running.Count > 0)
        {
            lines.Add(Starts(running));
            // One reason is the start itself, more say what else happens
            if (use.EachTime.Count > 1) lines.AddRange(use.EachTime);
        }
        else if (decision.Kinds is [var only]) lines.Add($"Claude möchte zum ersten Mal {KindSentences.Short(only.Name)} ({only.Name}).");
        else if (decision.Kinds.Count > 1) lines.Add($"Claude möchte zum ersten Mal mehrere Dinge tun ({string.Join(", ", decision.Kinds.Select(kind => kind.Name))}).");
        else
        {
            if (!decision.Reason.StartsWith("Claude ", StringComparison.Ordinal)) lines.Add("Claude möchte einen Befehl ausführen, den der Wächter nicht ganz prüfen kann.");
            lines.Add(decision.Reason);
        }

        var unread = use.Files.Where(file => file.Script is null).Select(file => Path.GetFileName(file.Path))
            .Concat(use.Unseen.Select(file => file.Name)).Take(ShownFiles).ToList();
        if (use.StartsCode && use.Files.Count == 0) lines.Add(NoFile);
        else if (unread.Count > 0) lines.Add($"Den Inhalt von {string.Join(", ", unread)} hat niemand gesehen.");
        return lines;
    }

    private static string Starts(IReadOnlyList<CalledFile> files)
    {
        var names = string.Join(", ", files.Take(ShownFiles).Select(file => Path.GetFileName(file.Path)));
        var programs = files.All(file => file.Script is null);
        var what = files.Count == 1
            ? programs ? "ein Programm" : "eine Datei mit Befehlen"
            : programs ? $"{files.Count} Programme" : $"{files.Count} Dateien mit Befehlen";
        return $"Claude möchte {what} starten: {names}";
    }

    private static string Describe(CalledFile file, bool inWorkFolder, int room)
    {
        List<string> lines = [$"Datei: {VisibleText.Of(file.Path)}"];
        if (file.Script is { } text) lines.Add(Lines(text).Length is var count and not 1 ? $"{count} Zeilen" : "1 Zeile");
        lines.Add(Blind);
        if (inWorkFolder) lines.Add("Die Datei liegt im Arbeitsordner, Claude kann sie selbst geschrieben haben.");
        if (file.Script is null) lines.Add("Programm, der Inhalt ist nicht lesbar.");
        else if (file.Script.Length > SecretRedactor.MaxLength) lines.Add("Der Inhalt ist zu groß, um ihn zu zeigen.");
        else lines.AddRange(Content(file.Script, room));
        return string.Join('\n', lines);
    }

    private static IEnumerable<string> Content(string script, int room)
    {
        var shown = SecretRedactor.Redact(script);
        if (shown != script) yield return "Geheimnisse im Inhalt sind ausgeblendet.";
        yield return "Inhalt:";
        // The mark keeps lines of the file apart from lines of the guard
        yield return CallSummary.CutInMiddle(string.Join('\n', Lines(shown).Select(line => "| " + VisibleText.Of(line))), room);
    }

    private static string[] Lines(string text) => text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
}
