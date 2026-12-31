namespace FloorZero.Tests.Support;

public static class SetupAnswers
{
    // Name, mail, device, owners, folders, released, blocked, blocked servers, publish servers, publish programs
    public static string[] Values(string projects) =>
        ["Ada Example", "ada@example.org", "desk", "acme; example-org", projects, "example.org/acme/tool", "blocked.example.org",
            "blocked", "cliphub; filmhub", "cliphub; clip-kit"];

    public static string[] Account(string folder) => ["main", folder];

    public static TextReader Lines(params string[] answers) => new StringReader(string.Concat(answers.Select(answer => answer + "\n")));
}
