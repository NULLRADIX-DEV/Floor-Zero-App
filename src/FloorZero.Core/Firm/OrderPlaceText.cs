namespace FloorZero.Core.Firm;

internal static class OrderPlaceText
{
    public static string Of(Order order, Project? project)
    {
        string[] lines = order switch
        {
            { Kind: OrderKind.Lead } => [ReadableRepo(order, project)],
            { Place: OrderPlace.Worktree } =>
            [
                $"- Branch: `{Known(order.Branch)}`. Er ist in deinem Arbeitsordner schon ausgecheckt.",
                $"- Basis-Branch: `{Known(order.BaseBranch)}`",
            ],
            { Place: OrderPlace.Folder } =>
            [
                $"- Du arbeitest direkt in `{Known(order.Folder)}`. Das ist der echte Ordner, keine Kopie.",
                .. order.Writable.Select(folder => $"- Schreiben darfst du auch in `{folder}`."),
                "- Ändere und lösch nur, was der Auftrag nennt.",
            ],
            _ => ["- Dein Arbeitsordner ist leer und gehört nur diesem Auftrag. Leg Ergebnisse dort ab."],
        };

        return string.Join('\n', ["## Arbeitsplatz", "", .. ProjectLine(project), .. lines]);
    }

    // For a new session that knows nothing of the one before
    public static string LeftBehind(Order order) => order switch
    {
        { Kind: OrderKind.Review } => "Die Sitzung davor ist verloren. Beginn die Prüfung von vorn.",
        { Kind: OrderKind.Lead } => Lost(
            "Teile können schon ausgegeben sein. Die offenen stehen unten in der Liste, fertige in den Nachrichten und als gemergte Pull Requests im Repo."),
        { Place: OrderPlace.Worktree } => Lost(
            "Offene Änderungen hat Floor Zero als Commit gesichert. "
            + $"Sieh nach mit `git status`, `git log origin/{Known(order.BaseBranch)}..HEAD` und `gh pr list --head {Known(order.Branch)} --state all`."
            + LastReport(order)),
        _ => Lost("Sieh nach, welche Dateien in den Ordnern schon angelegt oder geändert sind."),
    };

    public static IEnumerable<string> ProjectLine(Project? project) =>
        project is null ? [] : [$"- Projekt: {project.Name} ({project.Remote})"];

    public static string Known(string? value) =>
        value ?? throw new ArgumentException("The order has no work place yet.", nameof(value));

    private static string Lost(string whereToLook) =>
        $"Die Sitzung davor ist verloren, ihre Arbeit nicht. {whereToLook} Mach dort weiter und fang nicht von vorn an.";

    private static string LastReport(Order order) => order is { PullRequest: { } number, Commit: { } commit }
        ? $" Zuletzt gemeldet: Pull Request {number} mit Commit `{commit}`."
        : string.Empty;

    private static string ReadableRepo(Order order, Project? project) =>
        project is not null && project.Paths.TryGetValue(order.DeviceId, out var path)
            ? $"- Lesen kannst du das Repo in `{path}`. Der Ordner gehört dem CEO und kann älter sein als GitHub."
            : "- Dein Arbeitsordner ist leer. Code liest du auf GitHub mit `gh`, Notizen gehören in den Temp-Ordner.";
}
