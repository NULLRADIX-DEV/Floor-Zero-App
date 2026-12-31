using FloorZero.Core.Guarding;

namespace FloorZero.Core.Sessions;

// Tells Claude what the CEO decided about a held call
public static class DecisionMessage
{
    public static string Of(bool granted, string question) => granted
        ? $"Der CEO hat zugestimmt. Wiederhole genau diesen Aufruf:\n{Call(question)}"
        : $"Der CEO hat das abgelehnt, such einen anderen Weg. Es ging um diesen Aufruf:\n{Call(question)}";

    // Only the call: neither the heading nor what only the CEO reads about it
    private static string Call(string question)
    {
        var end = new[] { ApprovalSummary.FilesMark, ApprovalSummary.NamedMark }
            .Select(mark => question.IndexOf("\n\n" + mark, StringComparison.Ordinal))
            .Where(at => at >= 0)
            .Append(question.Length)
            .Min();
        var shown = question[..end];
        var command = shown.IndexOf("\nBefehl: ", StringComparison.Ordinal);
        return shown[((command < 0 ? shown.IndexOf('\n') : command) + 1)..];
    }
}
