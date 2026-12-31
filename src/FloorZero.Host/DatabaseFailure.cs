using FloorZero.Data;
using MySqlConnector;

namespace FloorZero.Host;

// Only the kind of the error counts, driver messages can hold a piece of the password
public static class DatabaseFailure
{
    private const string TooNew = "Das Datenbankschema ist neuer als dieses Floor Zero. Bitte Floor Zero aktualisieren.";
    private const string UnknownCompany =
        "In der Datenbank stehen mehrere Firmen, die dieses Geräts ist nicht dabei. Bitte floorzero setup ausführen und die Firma wählen.";
    private const string Busy = "Ein anderes Gerät richtet die Datenbank gerade ein, bitte gleich noch einmal.";
    private const string Unreachable =
        "Der Datenbank-Server ist nicht erreichbar. Bitte Server, Port und Netzwerk prüfen.";
    private const string Rejected = "Der Server antwortet, aber Benutzer, Passwort oder Name der Datenbank stimmt nicht.";

    public static string For(Exception exception, string otherwise) => exception switch
    {
        SchemaTooNewException => TooNew,
        CompanyUnknownException => UnknownCompany,
        TimeoutException => Busy,
        MySqlException driver when AsksForAnotherSignIn(driver) => Rejected,
        MySqlException driver => For(driver.ErrorCode, otherwise),
        _ => otherwise,
    };

    // The driver calls this unable to connect, but the server did answer
    private static bool AsksForAnotherSignIn(MySqlException driver) =>
        driver.ErrorCode == MySqlErrorCode.UnableToConnectToHost
        && driver.Message.StartsWith("Authentication method ", StringComparison.Ordinal);

    public static string For(MySqlErrorCode code, string otherwise) => code switch
    {
        MySqlErrorCode.UnableToConnectToHost => Unreachable,
        MySqlErrorCode.AccessDenied or MySqlErrorCode.DatabaseAccessDenied or MySqlErrorCode.UnknownDatabase => Rejected,
        _ => otherwise,
    };
}
