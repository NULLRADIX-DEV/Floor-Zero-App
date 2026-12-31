using FloorZero.Core.Sessions;
using FloorZero.Data;
using FloorZero.Host.Sessions;

namespace FloorZero.Host.Commands;

// Frees a session that was held, and ends one that never began
public sealed class ReleaseCommand(SessionStore sessions, TextWriter output)
{
    public async Task<int> RunAsync(string id, CancellationToken ct)
    {
        if (!Guid.TryParse(id, out var parsed) || await sessions.FindAsync(parsed, ct) is null)
        {
            return await SayAsync("Diese Sitzung gibt es auf diesem Gerät nicht.", ExitCodes.Failed);
        }

        using var held = SessionLock.TryTake(parsed);
        if (held is null)
        {
            return await SayAsync("Die Sitzung läuft gerade.", ExitCodes.Failed);
        }

        var session = (await sessions.FindAsync(parsed, ct))!;
        var file = SessionFile.Open(parsed);
        if (session.WorkFolder.Length == 0 && session.State != SessionState.Ended)
        {
            foreach (var message in file.Exists ? file.Unread.Select(line => line.Text) : session.Pending)
            {
                await output.WriteLineAsync($"Der Auftrag war: {message}");
            }

            await sessions.EndAsync(parsed, SessionState.Ended, null, [], ct);
            file.Delete();
            held.Discard();
            return await SayAsync("Die Sitzung hatte nie begonnen und ist beendet.", ExitCodes.Done);
        }

        // The file may be ahead of the database
        var reason = session.HoldReason ?? (file.Ending is { Ending: SessionEnding.Held } ending ? ending.HoldReason : null);
        if (reason is null)
        {
            return await SayAsync("Diese Sitzung ist nicht festgehalten.", ExitCodes.Failed);
        }

        await output.WriteLineAsync($"Festgehalten, weil: {reason}");
        file.KeepEnding(null);
        await sessions.EndAsync(parsed, SessionState.Parked, null, null, ct);
        return await SayAsync("Freigegeben, weiter mit `floorzero resume`.", ExitCodes.Done);
    }

    private async Task<int> SayAsync(string text, int code)
    {
        await output.WriteLineAsync(text);
        return code;
    }
}
