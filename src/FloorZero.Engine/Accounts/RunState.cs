using FloorZero.Engine.Claude;

namespace FloorZero.Engine.Accounts;

internal sealed class RunState(RunMessages messages, string configDirectory)
{
    public string? SessionId { get; private set; }

    // Claude keeps writing into this file
    public string? Transcript { get; private set; }

    public void Ended(ClaudeSession session, string? resumedFrom)
    {
        SessionId = session.SessionId ?? SessionId;
        if (SessionId is not null)
        {
            Transcript ??= messages.Worked && File.Exists(resumedFrom) ? resumedFrom : TranscriptLocator.Find(configDirectory, SessionId);
        }
    }

    public RunResult Result(RunOutcome outcome, string text, DateTimeOffset? retryAt) =>
        new(outcome, SessionId, Transcript, text, retryAt, messages.Close());
}
