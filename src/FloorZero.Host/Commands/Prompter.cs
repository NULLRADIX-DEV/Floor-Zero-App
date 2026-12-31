namespace FloorZero.Host.Commands;

internal sealed class Prompter(TextReader input, TextWriter output, IHiddenInput hidden)
{
    public const string Remove = "-";

    public void Say(string text) => output.WriteLine(text);

    // Enter keeps the old value
    public string Ask(string label, string? old, Func<string, string?> problem)
    {
        while (true)
        {
            var answer = ReadAnswer(string.IsNullOrEmpty(old) ? label : $"{label} [{old}]") is { Length: > 0 } typed ? typed : old ?? "";
            if (problem(answer) is not { } text)
            {
                return answer;
            }

            Say(text);
        }
    }

    public string AskRequired(string label, string? old) =>
        Ask(label, old, value => value.Length == 0 ? "Bitte etwas eingeben." : null);

    // Entries are never repeated, they can hold a secret
    public IReadOnlyList<string> AskList(string label, IReadOnlyList<string> old, Func<string, string?> problem)
    {
        while (true)
        {
            var shown = old.Count == 0 ? "" : $" [{string.Join("; ", old.Select(entry => problem(entry) is null ? entry : "(ungültig)"))}]";
            var answer = ReadAnswer($"{label} (mehrere mit ; trennen, {Remove} leert){shown}");
            IReadOnlyList<string> entries = answer switch
            {
                "" => old,
                Remove => [],
                _ => answer.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            };
            var problems = entries
                .Select((entry, index) => problem(entry) is { } text ? $"Eintrag {index + 1}: {text}" : null)
                .OfType<string>()
                .ToList();
            if (problems.Count == 0)
            {
                return entries;
            }

            Say(problems[0]);
        }
    }

    public bool Confirm(string question, bool defaultYes)
    {
        var answer = ReadAnswer($"{question} {(defaultYes ? "[J/n]" : "[j/N]")}").ToLowerInvariant();
        return answer.Length == 0 ? defaultYes : answer is "j" or "ja";
    }

    // Null keeps the old secret
    public string? AskSecret(string label, bool isSet)
    {
        while (true)
        {
            output.Write(isSet ? $"{label} [gesetzt]: " : $"{label}: ");
            var value = hidden.Read();
            output.WriteLine();
            if (!hidden.Discard())
            {
                return value.Length == 0 ? null : value;
            }

            Say("Bitte nur eine Zeile einfügen.");
        }
    }

    private string ReadAnswer(string prompt)
    {
        output.Write($"{prompt}: ");
        return input.ReadLine()?.Trim() ?? throw new HostException("Eingabe abgebrochen. Gespeichert wurde nichts.");
    }
}
