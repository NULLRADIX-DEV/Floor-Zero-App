namespace FloorZero.Core.Firm;

internal static class OrderEndText
{
    private const string TextOfDone = "`text` sagt in ein, zwei Sätzen, was fertig ist, `proof`";

    private const string WithPullRequest =
        "- Committe, push den Branch und öffne den Pull Request gegen den Basis-Branch, wenn es noch keinen gibt.\n"
        + "- Warte auf die Prüfungen auf GitHub.\n"
        + "- Ruf dann `report` mit `done`, `commit`, `pull_request`, `text` und `proof` auf. "
        + TextOfDone + " belegt es und nennt Abweichungen.\n"
        + "- Beende dann deine Runde.";

    private const string WithoutPullRequest =
        "- Es gibt keinen Commit und keinen Pull Request.\n"
        + "- Ruf `report` mit `done`, `text` und `proof` auf. "
        + TextOfDone + " enthält das Ergebnis, die Dateien mit Pfad und Abweichungen.\n"
        + "- Beende dann deine Runde.";

    private const string Parts =
        "- Gib die Teile mit `delegate` aus und beende deine Runde.\n"
        + "- Sind alle fertig, ruf `report` mit `done`, `text` und `proof` auf. "
        + TextOfDone + " nennt die Pull Requests mit ihrem Beweis und Abweichungen.";

    private const string Verdict =
        "- Eigene Dateien und Testergebnisse legst du nur im Temp-Ordner ab.\n"
        + "- Ohne Befund rufst du `report` mit `passed` auf, sonst mit `changes`. In `text` steht der Beleg. Beende dann deine Runde.\n"
        + "- Nenne alle Befunde auf einmal, denn nach wenigen Runden hält Floor Zero den Auftrag an.\n"
        + "- Geschmack und Kleinigkeiten ohne Folgen sind kein Grund für `changes`.\n"
        + "- Kannst du nicht prüfen, rate kein Urteil, sondern melde `blocked` mit dem Grund.\n"
        + "- Der geprüften Person schreibst du nicht, sie bekommt deinen Befund mit `changes`.\n"
        + "- Fragt der CEO dich etwas, antworte dem CTO mit `message`.";

    public static string Of(Order order) => "## Abschluss\n\n" + order switch
    {
        { Kind: OrderKind.Review } => $"{ReviewTask(order.Check)}\n{Verdict}",
        { Kind: OrderKind.Lead } => Parts,
        { Place: OrderPlace.Worktree } => WithPullRequest,
        _ => WithoutPullRequest,
    };

    // Complete on its own, a specialist may stand in for a reviewer
    private static string ReviewTask(ReviewCheck? check) =>
        "- In diesem Auftrag prüfst du nur: keine Änderung, kein Commit, kein Push, kein Kommentar auf GitHub.\n" + check switch
        {
            ReviewCheck.Runs =>
                "- Führ den Stand aus: Bau ihn, lass alle Tests laufen und benutz ihn so, wie der CEO es täte. Zu jedem Befund gehören Befehl und Ergebnis.\n"
                + "- Container, Datenbankserver und Dienste startest und erreichst du nicht selbst. Brauchen die Tests einen, nimm den, den der Beweis oder die Umgebung nennt. Fehlt er, melde `blocked` und nenne ihn.\n"
                + "- Baut der Stand wegen des Codes nicht, ist das ein Befund. Fehlt nur etwas in deiner Umgebung, ist es keiner, dann melde `blocked`.",
            ReviewCheck.Logic =>
                "- Lies den Unterschied ganz und such Fehler, Fehlendes und Überflüssiges. Zu jedem Befund gehören Datei, Zeile und ein Fall, in dem es schiefgeht.",
            _ => throw new ArgumentException("The review has no check.", nameof(check)),
        };
}
