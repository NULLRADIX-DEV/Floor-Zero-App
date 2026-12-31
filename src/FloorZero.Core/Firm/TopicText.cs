using System.Text;
using FloorZero.Core.Text;

namespace FloorZero.Core.Firm;

public static class TopicText
{
    private const int NewestMessages = 40;
    private const int HistoryBytes = 32 * 1024;

    private const string HistoryHead = "## Bisheriger Verlauf\n\nDieses Gespräch läuft schon, nur deine Sitzung ist neu. Unter deinem Namen stehen deine Antworten, das Neueste steht unten.";
    private const string OlderMissing = "Ältere Nachrichten fehlen hier.";

    private const string HistoryEnd =
        "Steht nach deiner letzten Antwort noch eine Nachricht, ist sie offen. Bearbeite sie jetzt. Aufträge, die du schon ausgegeben hast, gibst du nicht noch einmal aus.";

    public static string First(IReadOnlyList<Project> projects, Guid deviceId) => projects.Count == 0
        ? "## Projekte\n\nFloor Zero kennt noch kein Projekt. Braucht die Arbeit ein Repo, frag den CEO danach."
        : string.Join("\n\n",
            "## Projekte",
            string.Join('\n', projects.Select(project => $"- {project.Name} ({project.Remote}): {PlaceOf(project, deviceId)}")),
            "In `project` schreibst du die Adresse aus der Klammer, sie ist eindeutig. Die Ordner gehören dem CEO, lies dort nur. Sie können älter sein als GitHub. Projekte auf einem anderen Gerät vergibst du genauso, der Auftrag läuft dann dort.");

    public static string Resume(Topic topic, IReadOnlyList<Order> open, IReadOnlyList<Person> people, IReadOnlyList<Question> questions, Plan? plan) =>
        TextParts.Join(
            PlanGateOf(topic, plan),
            "## Offene Aufträge",
            open.Count == 0 ? "Kein Auftrag ist offen." : $"{Orders(open, people)}\n\nGib nichts davon noch einmal aus.",
            questions.Count == 0
                ? null
                : "Offene Fragen an den CEO, stell sie nicht noch einmal:\n"
                    + string.Join('\n', questions.Select(question => $"- {question.Number}: {TextParts.OneLine(question.Text)}")));

    public static string LatestPlan(Plan plan) => TextParts.Join(
        "## Plan des Themas",
        $"Fassung {plan.Version}, {DecisionOn(plan)}: {TextParts.OneLine(plan.Title)}",
        TextParts.PlanBlock(plan.Markdown));

    public static string History(IReadOnlyList<Message> messages, IReadOnlyList<Person> people)
    {
        // An undelivered message still comes on its own, its number must be new then
        var known = messages
            .Where(message => message.Target.TopicId is not null && (message.ForCeo || message.DeliveredAt is not null))
            .Select(message => MessageText.Of(message, people))
            .ToList();
        var kept = Newest(known, HistoryBytes - Encoding.UTF8.GetByteCount(Assemble([OlderMissing, string.Empty])));
        return Assemble(kept.Count < known.Count ? [OlderMissing, .. kept] : kept);
    }

    private static List<string> Newest(List<string> entries, int budget)
    {
        var kept = new List<string>();
        foreach (var entry in entries.AsEnumerable().Reverse().Take(NewestMessages))
        {
            var size = Encoding.UTF8.GetByteCount(entry) + 2;
            if (size > budget)
            {
                if (kept.Count == 0) kept.Add(Utf8Limit.Cut(entry, budget));
                break;
            }

            budget -= size;
            kept.Insert(0, entry);
        }

        return kept;
    }

    private static string Assemble(IEnumerable<string> entries) => TextParts.Join([HistoryHead, .. entries, HistoryEnd]);

    private static string Orders(IReadOnlyList<Order> open, IReadOnlyList<Person> people)
    {
        var numbers = open.ToDictionary(order => order.Id, order => order.Number);
        return string.Join('\n', open.Select(order =>
            $"- {order.Number}{PartOf(order, numbers)}: {TextParts.OneLine(order.Title)}, {TextParts.NameOf(order.PersonId, people)} ({StateOf(order)})"));
    }

    private static string? PlanGateOf(Topic topic, Plan? plan) => topic.Plan switch
    {
        PlanGate.Required when plan is { Approved: null } =>
            $"Fassung {plan.Version} des Plans wartet auf die Entscheidung des CEO. Bis dahin beginnt kein Auftrag. Eine neue Fassung speicherst du nur, wenn er etwas ändern will.",
        PlanGate.Required => "Dieses Thema wartet auf einen Plan. Bis der CEO ihn freigibt, beginnt kein Auftrag.",
        _ => null,
    };

    private static string DecisionOn(Plan plan) => plan.Approved switch
    {
        null => "wartet auf den CEO",
        true => "vom CEO freigegeben",
        false => "vom CEO abgelehnt",
    };

    private static string PlaceOf(Project project, Guid deviceId) =>
        project.Paths.TryGetValue(deviceId, out var path) ? $"`{path}`" : "nur auf einem anderen Gerät";

    private static string PartOf(Order order, Dictionary<Guid, long> numbers) =>
        order.ParentId is { } parent && numbers.TryGetValue(parent, out var number) ? $", Teil von {number}" : string.Empty;

    private static string StateOf(Order order) => order.State switch
    {
        OrderState.Waiting => "wartet",
        OrderState.Running => "läuft",
        OrderState.NeedsCeo => "braucht den CEO",
        OrderState.InReview => "in Prüfung",
        OrderState.Parked => "geparkt" + ReasonOf(order.ParkReason),
        OrderState.Done => "fertig",
        OrderState.CheckedOff => "abgehakt",
        OrderState.Cancelled => "abgebrochen",
        _ => throw new ArgumentOutOfRangeException(nameof(order), order.State, null),
    };

    private static string ReasonOf(ParkReason? reason) => reason switch
    {
        ParkReason.Alarm => ", der Feueralarm ist an",
        ParkReason.Accounts => ", das Konto ist voll",
        ParkReason.Offline => ", eine Verbindung fehlt",
        ParkReason.Budget => ", das Budget ist aufgebraucht",
        ParkReason.Orders => ", wartet auf seine Teile",
        ParkReason.Stopped => ", läuft von selbst weiter",
        ParkReason.Stuck => ", geht erst nach einer Nachricht weiter",
        _ => string.Empty,
    };
}
