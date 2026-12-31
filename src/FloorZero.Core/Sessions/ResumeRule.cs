namespace FloorZero.Core.Sessions;

public static class ResumeRule
{
    private const string NoWorktree = "Der Arbeitsordner fehlt.";
    private const string NoTranscript = "Das Protokoll der Sitzung fehlt, die Arbeit kann nicht fortgesetzt werden.";

    public static ResumeStep Decide(ResumeFacts facts)
    {
        if (facts.State is not (SessionState.Running or SessionState.Parked))
        {
            return new ResumeStep(ResumeAction.Skip);
        }

        if (facts.HoldReason is not null)
        {
            return new ResumeStep(ResumeAction.StayHeld, facts.HoldReason);
        }

        if (!facts.WorktreeExists)
        {
            return new ResumeStep(ResumeAction.Hold, NoWorktree);
        }

        if (facts.TranscriptFound)
        {
            return new ResumeStep(ResumeAction.Continue);
        }

        // Claude never began, so the order can be given again
        return !facts.HasClaudeSession && facts.HasPending
            ? new ResumeStep(ResumeAction.StartOver)
            : new ResumeStep(ResumeAction.Hold, NoTranscript);
    }
}
