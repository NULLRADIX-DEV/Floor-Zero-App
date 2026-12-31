using System.Globalization;
using FloorZero.Core.Sessions;
using FloorZero.Core.Text;
using FloorZero.Engine.Accounts;

namespace FloorZero.Host.Sessions;

// What the CEO reads when a session is done, parked or held
public static class SessionReport
{
    public static void Write(TextWriter output, Guid sessionId, SessionEnding ending, RunFacts facts, IReadOnlyList<StoredLine> unread)
    {
        if (facts.Result is { Text.Length: > 0 } result)
        {
            output.WriteLine(SecretRedactor.Redact(result.Text));
        }

        if (Trouble(facts, ending) is { } trouble)
        {
            output.WriteLine(trouble);
        }

        if (ending is SessionEnding.Failed or SessionEnding.Broken && facts.ClaudeErrors.Length > 0)
        {
            output.WriteLine($"Meldung von Claude Code:\n{SecretRedactor.Redact(facts.ClaudeErrors)}");
        }

        if (NextStep(sessionId, ending, facts.Result) is { } next)
        {
            output.WriteLine(next);
        }

        foreach (var line in unread)
        {
            output.WriteLine($"Noch nicht zugestellt: {line.Text}");
        }
    }

    public static void Cost(TextWriter output, decimal total)
    {
        if (total > 0)
        {
            output.WriteLine($"Kosten dieser Sitzung: {total.ToString("0.00##", CultureInfo.InvariantCulture)} USD");
        }
    }

    private static string? Trouble(RunFacts facts, SessionEnding ending)
    {
        if (facts.Violation is not null)
        {
            return facts.Violation;
        }

        if (facts.Failure is not null)
        {
            return Failure.Describe(facts.Failure);
        }

        return facts is { GuardLost: true, Result: null } && ending == SessionEnding.Broken ? "Der Wächter ist nicht mehr erreichbar." : null;
    }

    private static string? NextStep(Guid sessionId, SessionEnding ending, RunResult? result) => ending switch
    {
        SessionEnding.Held => $"`floorzero release {sessionId}` zeigt den Grund und gibt die Sitzung frei.",
        SessionEnding.AwaitingCeo => "Wartet auf den CEO: `floorzero approvals`, danach `floorzero resume`.",
        SessionEnding.Waiting when result?.RetryAt is { } at =>
            $"Geparkt bis {at.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}, dann `floorzero resume`.",
        SessionEnding.Waiting => "Geparkt. Sobald das Konto frei ist: `floorzero resume`.",
        SessionEnding.Interrupted or SessionEnding.Broken => "Geparkt, weiter mit `floorzero resume`.",
        SessionEnding.Failed => "Geparkt. Ursache beheben, dann `floorzero resume`.",
        _ => null,
    };
}
