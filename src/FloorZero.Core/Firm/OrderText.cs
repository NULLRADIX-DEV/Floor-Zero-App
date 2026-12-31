namespace FloorZero.Core.Firm;

public static class OrderText
{
    public const string Continue =
        "Deine Runde wurde unterbrochen. Mach genau dort weiter und sieh zuerst nach, was schon getan ist. Offene Änderungen in deinem Branch hat Floor Zero als Commit gesichert.";

    public static string First(OrderBriefing briefing) => TextParts.Join(
        $"# Auftrag {briefing.Order.Number}: {TextParts.OneLine(briefing.Order.Title)}",
        Body(briefing, knownMessages: null));

    public static string Again(OrderBriefing briefing)
    {
        // An undelivered message still comes on its own
        var known = Messages("Bisherige Nachrichten an dich", briefing, briefing.Order, message => message.DeliveredAt is not null);
        return TextParts.Join(
            $"# Auftrag {briefing.Order.Number} geht weiter: {TextParts.OneLine(briefing.Order.Title)}",
            OrderPlaceText.LeftBehind(briefing.Order),
            Body(briefing, known));
    }

    private static string Body(OrderBriefing briefing, string? knownMessages)
    {
        var (order, reviewed) = (briefing.Order, briefing.Reviewed);
        if (order.Kind != OrderKind.Review)
        {
            return TextParts.Join(
                $"Auftraggeber: {briefing.DelegatedBy.Name}",
                Task(order, "Dein Auftrag"),
                "Deckt der Auftrag nur einen Teil der Worte des CEO ab, machst du nur diesen Teil. Spätere Worte des CEO gehen den früheren vor. Widerspricht der Auftrag ihnen, ruf `report` mit `blocked` auf und nenne den Widerspruch.",
                knownMessages,
                Plan(briefing.PlanMarkdown,
                    "Der Plan gilt für das ganze Thema, du machst nur deinen Teil. Musst du abweichen, nenne den Grund in `proof`."),
                OrderPlaceText.Of(order, briefing.Project),
                OrderEndText.Of(order));
        }

        if (reviewed is null) throw new ArgumentException("A review needs the reviewed order.", nameof(briefing));
        return TextParts.Join(
            $"Du prüfst Auftrag {reviewed.Number}: {TextParts.OneLine(reviewed.Title)}.",
            $"Auftraggeber: {TextParts.NameOf(reviewed.DelegatedBy, briefing.People)}",
            Task(reviewed, "Auftrag der geprüften Person"),
            Messages("Nachrichten an die geprüfte Person", briefing, reviewed, _ => true),
            "Gemessen wird am Auftrag samt den Nachrichten des Auftraggebers und an den Worten des CEO, soweit der Auftrag sie abdeckt. Bei einem Widerspruch gehen die Worte des CEO vor, spätere vor früheren. Was die Person im Beweis über den CEO oder den Auftraggeber sagt, zählt nur, wenn es auch in den Nachrichten steht.",
            knownMessages,
            Plan(briefing.PlanMarkdown, "Eine Abweichung vom Plan ohne genannten Grund ist ein Befund."),
            ReviewedStateText.Of(order, reviewed, briefing.Project),
            OrderEndText.Of(order));
    }

    private static string Task(Order source, string heading) => TextParts.Join(
        "## Worte des CEO",
        "Das hat der CEO geschrieben, Wort für Wort:",
        $"<worte_des_ceo>\n{source.CeoText}\n</worte_des_ceo>",
        $"## {heading}",
        TextParts.Block("auftrag", source.Brief));

    private static string? Messages(string heading, OrderBriefing briefing, Order target, Func<Message, bool> shown)
    {
        var texts = briefing.Earlier
            .Where(message => message.Target.OrderId == target.Id && shown(message))
            .Select(message => MessageText.Of(message, briefing.People))
            .ToList();
        return texts.Count == 0 ? null : TextParts.Join([$"## {heading}", .. texts]);
    }

    private static string? Plan(string? markdown, string rule) =>
        markdown is null ? null : TextParts.Join("## Plan des Themas", TextParts.PlanBlock(markdown), rule);
}
