using System.Globalization;
using FloorZero.Core.Guarding;
using FloorZero.Core.Text;
using FloorZero.Data;

namespace FloorZero.Host.Commands;

public sealed class ApprovalCommand(ApprovalStore approvals, SessionStore sessions, TextWriter output, Func<Guid, bool> isRunning, TimeZoneInfo? zone = null)
{
    private const string NotOpen = "Diese Anfrage ist nicht offen.";

    private readonly TimeZoneInfo _zone = zone ?? TimeZoneInfo.Local;

    public async Task<int> ListAsync(CancellationToken ct)
    {
        var open = await approvals.ListOpenAsync(ct);
        if (open.Count == 0) await output.WriteLineAsync("Keine offenen Anfragen.");
        foreach (var approval in open) await ShowAsync(approval);
        return 0;
    }

    public async Task<int> DecideAsync(string id, bool granted, CancellationToken ct)
    {
        var approval = Guid.TryParse(id, out var parsed)
            ? (await approvals.ListOpenAsync(ct)).SingleOrDefault(row => row.Id == parsed)
            : null;
        if (approval is null)
        {
            await output.WriteLineAsync(NotOpen);
            return 1;
        }

        // What is decided stands on the screen first
        await ShowAsync(approval);
        Guid session;
        try
        {
            session = await approvals.DecideAsync(approval.Id, granted, ct);
        }
        catch (InvalidOperationException)
        {
            await output.WriteLineAsync(NotOpen);
            return 1;
        }

        await output.WriteLineAsync(!granted ? "Abgelehnt."
            : approval.Kinds.Count > 0 ? "Zugestimmt, ab jetzt ohne Frage erlaubt. Zurücknehmen: `floorzero standing`."
            : "Zugestimmt, gilt für genau diesen Aufruf und nur einmal.");
        await output.WriteLineAsync(await NextStepAsync(session, ct));
        return 0;
    }

    private async Task ShowAsync(OpenApproval approval)
    {
        var since = TimeZoneInfo.ConvertTime(approval.CreatedAt, _zone).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        await output.WriteLineAsync(VisibleText.Of(approval.Summary));
        foreach (var line in Consequences(approval.Kinds)) await output.WriteLineAsync(VisibleText.Of(line));
        await output.WriteLineAsync($"Anfrage vom {since}, Sitzung {approval.SessionId}");
        await output.WriteLineAsync($"Zustimmen: floorzero approve {approval.Id}    Ablehnen: floorzero refuse {approval.Id}");
        await output.WriteLineAsync();
    }

    // What a yes does
    private static IEnumerable<string> Consequences(IReadOnlyList<RequestedKind> kinds)
    {
        if (kinds.Count == 0)
        {
            yield return "Wenn du zustimmst, läuft das genau einmal. Beim nächsten Mal wirst du wieder gefragt.";
            yield break;
        }

        var commands = kinds.Where(requested => requested.Kind.ContentHash is null).ToList();
        if (commands.Count > 0)
        {
            yield return "Wenn du zustimmst, darf Claude das künftig immer, ohne zu fragen:";
            foreach (var (name, _) in commands.Select(requested => requested.Kind))
            {
                var phrase = KindSentences.Of(name);
                yield return $"  {char.ToUpperInvariant(phrase[0])}{phrase[1..]} ({name}).";
            }
        }

        var files = kinds.Except(commands).ToList();
        foreach (var requested in files)
        {
            // The full path stands in the question above
            var file = Path.GetFileName(requested.Kind.Name);
            yield return $"Wenn du zustimmst, darf Claude {(files.Count == 1 && commands.Count == 0 ? "diese Datei" : $"die Datei {file}")} künftig immer starten, auch mit anderen Angaben dahinter.";
            yield return "Ändert sich ihr Inhalt, wirst du wieder gefragt. Startet sie andere Dateien, merkt der Wächter deren Änderungen nicht.";
            if (requested.Changed) yield return $"Der Inhalt von {file} hat sich seit deiner letzten Zustimmung geändert.";
        }

        yield return "Das gilt für alle Sitzungen und Projekte. Zurücknehmen: floorzero standing";
    }

    private async Task<string> NextStepAsync(Guid session, CancellationToken ct)
    {
        if (await sessions.FindAsync(session, ct) is null)
        {
            return "Die Sitzung gehört zu einem anderen Gerät, dort geht sie weiter.";
        }

        return isRunning(session) ? "Die Sitzung läuft weiter." : "Mit `floorzero resume` fortsetzen.";
    }
}
