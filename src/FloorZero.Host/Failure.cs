using System.ComponentModel;
using System.Data.Common;
using FloorZero.Data;
using MySqlConnector;

namespace FloorZero.Host;

// The one place that turns an exception into a sentence for the CEO, foreign texts stay out
public static class Failure
{
    private const string Refused = "Die Datenbank hat die Anfrage abgelehnt. Bitte `floorzero setup` ausführen und noch einmal versuchen.";

    public static string Describe(Exception exception) => exception switch
    {
        HostException => exception.Message,
        SchemaTooNewException or CompanyUnknownException or MySqlException => DatabaseFailure.For(exception, Refused),
        DbException => Refused,
        IOException or UnauthorizedAccessException => "Eine Datei ließ sich nicht lesen oder schreiben. Bitte Rechte und freien Platz prüfen.",
        Win32Exception => "Ein Programm ließ sich nicht starten. Bitte prüfen, ob git und Claude Code installiert sind.",
        _ => "Unerwarteter Fehler. Bitte noch einmal versuchen.",
    };
}
