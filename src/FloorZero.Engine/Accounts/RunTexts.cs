using System.Globalization;

namespace FloorZero.Engine.Accounts;

internal static class RunTexts
{
    public const string Continue = "Mach genau dort weiter. Prüfe zuerst den Stand im Arbeitsordner.";

    public const string Finish =
        "Das Konto ist voll. Fehlt nur noch wenig, mach es fertig. Sonst committe, pushe deinen Branch, notiere den Stand und hör auf. Beginne nichts Neues.";

    public const string Full = "Das Konto ist voll.";

    public const string Busy = "Das Konto ist belegt.";

    public const string FullWithoutKey = "Das Konto ist voll und es ist kein API-Schlüssel hinterlegt.";

    public const string TooManyCrashes = "Claude Code ist zu oft abgestürzt, die Sitzung wurde beendet.";

    public const string KeyUnreadable = "Das Konto ist voll und der API-Schlüssel ist nicht lesbar.";

    public const string KeyNotUsed = "Der API-Schlüssel wird dafür nicht benutzt.";

    public const string KeyNotReadable = "Der API-Schlüssel ist nicht lesbar.";

    public const string FinishingEnded = "Der Abschlusslauf ist beendet, der Stand liegt im Arbeitsordner.";

    public static string ExtraCost(DateTimeOffset until, TimeProvider time) =>
        $"Das Konto würde jetzt extra kosten. Es ruht bis {At(until, time)}.";

    public static string FinishFailed(string error) => $"Der Abschlusslauf konnte nicht laufen ({error}), der Stand liegt im Arbeitsordner.";

    public static string KeyRefused(string error) =>
        $"Der Abschlusslauf wurde abgewiesen ({Reason(error)}), bitte den API-Schlüssel prüfen. Der Stand liegt im Arbeitsordner.";

    public static string ProgramsStopped(string result) => $"{result}\n\nNoch laufende Programme wurden beendet.".TrimStart();

    public static string MissingTranscript(string? sessionId) =>
        $"Das Protokoll der Sitzung {sessionId ?? "(unbekannt)"} wurde nicht gefunden, die Arbeit kann nicht fortgesetzt werden.";

    public static string Unusable(string error) => $"Das Konto ist nicht nutzbar: {Reason(error)}.";

    // With the date when it is not today
    private static string At(DateTimeOffset moment, TimeProvider time)
    {
        var local = TimeZoneInfo.ConvertTime(moment, time.LocalTimeZone);
        var today = TimeZoneInfo.ConvertTime(time.GetUtcNow(), time.LocalTimeZone).Date;
        return local.ToString(local.Date == today ? "HH:mm" : "dd.MM. HH:mm", CultureInfo.InvariantCulture);
    }

    private static string Reason(string error) => error switch
    {
        "authentication_failed" => "nicht angemeldet",
        "oauth_org_not_allowed" => "Organisation nicht zugelassen",
        "account_on_hold" => "gesperrt",
        "verification_required" => "Bestätigung nötig",
        "billing_error" => "Abrechnungsproblem",
        _ => error,
    };
}
