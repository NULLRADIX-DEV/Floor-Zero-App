using System.Text.RegularExpressions;

namespace FloorZero.Core.Firm;

internal static class TextParts
{
    public static string Join(params IEnumerable<string?> parts) => string.Join("\n\n", parts.OfType<string>());

    public static string OneLine(string text) => text.ReplaceLineEndings(" ");

    public static string Quote(string text) => $"> {text.ReplaceLineEndings("\n> ")}";

    public static string NameOf(Guid? personId, IReadOnlyList<Person> people) =>
        people.FirstOrDefault(person => person.Id == personId)?.Name ?? "Unbekannter Kollege";

    // No text can close its own block
    public static string Block(string tag, string text)
    {
        var closing = new Regex($@"<[\s\p{{Cf}}]*/[\s\p{{Cf}}]*{tag}[\s\p{{Cf}}]*>?",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
        return $"<{tag}>\n{closing.Replace(text, $"[/{tag}]")}\n</{tag}>";
    }

    public static string PlanBlock(string markdown) => Block("plan", markdown);
}
