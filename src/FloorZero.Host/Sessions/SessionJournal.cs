using System.Globalization;
using FloorZero.Core.Events;
using FloorZero.Core.Text;
using FloorZero.Data;

namespace FloorZero.Host.Sessions;

// What one event leaves behind: a row for the log, data of the session and a line for the CEO
public sealed class SessionJournal(
    HostContext host, Guid sessionId, EventOutbox outbox, SessionWrites writes, SessionStore sessions, SessionFile file)
{
    private string? _storedId;
    private bool _warnedAboutCost;

    public void Record(ClaudeEvent claudeEvent)
    {
        if (EventDescription.Of(claudeEvent) is { } described)
        {
            Post(described.Kind, described.Summary, described.Detail);
        }

        switch (claudeEvent)
        {
            // The receipt has put the id into the file, the database follows
            case MessageAccepted when file.ClaudeSessionId is { } id && id != _storedId:
                _storedId = id;
                writes.Add(ct => sessions.SetClaudeSessionAsync(sessionId, id, ct));
                break;
            case TurnEnded { CostUsd: > 0 } turn:
                Post(FloorEvent.CostKind, turn.CostUsd.ToString(CultureInfo.InvariantCulture), null);
                break;
            // Another version may have dropped the field
            case TurnEnded when host.VersionWarning is not null && !_warnedAboutCost:
                _warnedAboutCost = true;
                host.Error.WriteLine("Diese Version von Claude Code meldet keine Kosten.");
                break;
            case AssistantText text:
                host.Output.WriteLine(SecretRedactor.Redact(text.Text));
                break;
            case ToolCalled call:
                host.Output.WriteLine($"> {call.Tool}");
                break;
        }
    }

    private void Post(string kind, string summary, string? detail) => outbox.Post(new FloorEvent(
        Guid.CreateVersion7(), host.Settings.CompanyId, host.Settings.DeviceId, null, null, sessionId, kind, summary, detail,
        host.Time.GetUtcNow()));
}
