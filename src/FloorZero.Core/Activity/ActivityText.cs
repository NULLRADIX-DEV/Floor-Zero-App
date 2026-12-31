using FloorZero.Core.Guarding;
using static FloorZero.Core.Activity.Told;

namespace FloorZero.Core.Activity;

public static class ActivityText
{
    // As much of a detail as a list loads, so a live line and a loaded one say the same
    public const int DetailRead = 2000;

    public static IReadOnlyList<string> KindsReadingDetail { get; } = [LogGroups.ToolKind, "tool_error", "tool_denied"];

    private const string SomethingFailed = "Etwas hat nicht geklappt";

    // The detail may be cut off, it then gives what it still holds
    public static Activity Of(string kind, string summary, string? detail) => kind.ToLowerInvariant() switch
    {
        LogGroups.ToolKind => ToolText.Of(summary, ToolInput.Read(Beginning(detail))),
        "text" => Talking(Line(summary, LineKind.Prose) ?? "Schreibt eine Nachricht"),
        "turn" => Free("Ist mit dieser Runde fertig"),
        "turn_error" => Free("Ist mit dieser Runde nicht fertig geworden"),
        "tool_denied" => NotDone(summary, detail),
        "tool_error" => NotDone(null, detail, "Das hat nicht geklappt"),
        "broken" or "error" => Running(SomethingFailed),
        "account" => Running("Das Konto lässt sich nicht nutzen"),
        "tool_done" => Running("Schritt erledigt"),
        "session" => Thinking("Beginnt zu arbeiten"),
        "limit_reached" => Running("Das Konto ist vorerst aufgebraucht"),
        "limit_extra" => Running("Das Konto kostet jetzt extra"),
        "limit" => Limit(summary),
        "question.blocking" => Waiting("Wartet auf deine Antwort"),
        "question.answered" => Free(After("Du hast geantwortet", Line(summary, LineKind.Prose))),
        "approval.granted" => Free("Du hast zugestimmt"),
        "approval.refused" => Free("Du hast abgelehnt"),
        var other when other.StartsWith("question.", StringComparison.Ordinal) => Free("Neues zu einer Frage an dich"),
        var other when other.StartsWith("approval.", StringComparison.Ordinal) => Free("Neues zu einer Zustimmung"),
        "device" => Free(Line(summary) ?? "Etwas ist passiert"),
        _ => Free("Etwas ist passiert"),
    };

    private static Activity Limit(string summary) =>
        summary.EndsWith(": allowed_warning", StringComparison.Ordinal) ? Thinking("Das Konto ist bald aufgebraucht")
        : Thinking("Meldet den Stand des Kontos");

    private static Activity NotDone(string? tool, string? detail, string? otherwise = null)
    {
        var name = tool is null ? null : ToolText.Name(tool);
        var notRun = name is null ? "Nicht ausgeführt" : $"Nicht ausgeführt ({name})";
        const string hookMark = " hook error: ";
        var reason = detail ?? "";
        var fromHook = reason.StartsWith("PreToolUse:", StringComparison.Ordinal)
            && reason.IndexOf(hookMark, StringComparison.Ordinal) >= 0;
        if (fromHook) reason = reason[(reason.IndexOf(hookMark, StringComparison.Ordinal) + hookMark.Length)..];

        if (reason.StartsWith(RefusalTexts.Halted, StringComparison.Ordinal))
            return Waiting($"{notRun}, braucht erst deine Zustimmung");
        if (reason.StartsWith(RefusalTexts.Refused, StringComparison.Ordinal))
            return Running($"{notRun}, du hast es abgelehnt");
        return fromHook || reason.StartsWith(RefusalTexts.GuardStopped, StringComparison.Ordinal)
            ? Running($"{notRun}, der Wächter hat es gestoppt")
            : Running(otherwise ?? notRun);
    }

    // Counted as the database counts, in characters and not in halves of them
    private static string? Beginning(string? detail)
    {
        if (detail is null || detail.Length <= DetailRead) return detail;

        var (characters, length) = (0, 0);
        foreach (var rune in detail.EnumerateRunes())
        {
            if (characters++ == DetailRead) break;
            length += rune.Utf16SequenceLength;
        }

        return detail[..length];
    }
}
