namespace FloorZero.Guard;

internal sealed record HostAnswer(HookStage Stage, string Decision, string Reason)
{
    public static HostAnswer Parse(byte[] body, HookStage stage)
    {
        const string unreadable = "Die Antwort des Hosts ist nicht lesbar.";
        using var document = Json.ParseObject(body, unreadable);
        var answer = document.RootElement;
        return answer.EnumerateObject().Count() == 3
               && Json.Text(answer, "event") == stage.Event
               && Json.Text(answer, "decision") is { } decision && stage.Decisions.Contains(decision)
               && Json.Text(answer, "reason") is { } reason
            ? new HostAnswer(stage, decision, reason)
            : throw new Refusal(unreadable);
    }
}
