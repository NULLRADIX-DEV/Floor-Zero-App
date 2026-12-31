namespace FloorZero.Core.Firm;

public static class RoleText
{
    private const string Specialist = "specialist";

    private static readonly Dictionary<string, (string Title, string File)> Roles = new()
    {
        ["cto"] = ("CTO", "cto"),
        ["dev-manager"] = ("Manager Entwicklung", "dev-manager"),
        ["logic-reviewer"] = ("Logik-Review", "logic-reviewer"),
        ["allrounder"] = ("Allrounder", Specialist),
        ["backend"] = ("Backend", Specialist),
        ["frontend"] = ("Frontend", Specialist),
        ["devops"] = ("Server und DevOps", Specialist),
        ["tester"] = ("Tester", "tester"),
    };

    public static string For(Person person, IReadOnlyList<Person> people, string? houseRules) => string.Join("\n\n",
        $"Du bist {person.Name}, {RoleOf(person).Title} bei Floor Zero, einer Firma aus KI-Agents. Der CEO ist ein Mensch.",
        Read("common"),
        Read(RoleOf(person).File),
        Colleagues(people.Where(other => other.Id != person.Id)),
        HouseRules(houseRules));

    private static (string Title, string File) RoleOf(Person person) => Roles.GetValueOrDefault(person.Role, (person.Role, Specialist));

    private static string Colleagues(IEnumerable<Person> others) =>
        "## Dein Team\n\nWerkzeuge erwarten den vollen Namen.\n\n" + string.Join('\n', others.Select(Colleague));

    private static string Colleague(Person person) =>
        $"- {person.Name}: {RoleOf(person).Title}{(person.Role == "allrounder" ? ", auch für alles ohne eigene Fachperson" : string.Empty)}";

    private static string HouseRules(string? text) => string.IsNullOrWhiteSpace(text)
        ? "## Regeln des CEO\n\nDie Regeldatei des CEO fehlt oder ist leer. Es gelten nur die Regeln oben."
        : $"## Regeln des CEO\n\nSie gehen allem darüber vor.\n\n{text}";

    private static string Read(string name)
    {
        using var reader = new StreamReader(typeof(RoleText).Assembly.GetManifestResourceStream($"{name}.md")!);
        return reader.ReadToEnd().ReplaceLineEndings("\n").Trim();
    }
}
