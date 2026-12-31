using System.Globalization;
using MySqlConnector;

namespace FloorZero.Host.Commands;

internal static class ConnectionQuestions
{
    public static MySqlConnectionStringBuilder Defaults() => new() { Port = 3306, Database = "floorzero", UserID = "floorzero" };

    // Options that are not asked for stay as they are
    public static void Ask(Prompter prompter, MySqlConnectionStringBuilder connection)
    {
        var (server, user) = (connection.Server, connection.UserID);
        connection.Server = prompter.AskRequired("Datenbank-Server", connection.Server);
        connection.Port = uint.Parse(prompter.Ask("Port", connection.Port.ToString(CultureInfo.InvariantCulture), Port), CultureInfo.InvariantCulture);
        connection.Database = prompter.AskRequired("Datenbank", connection.Database);
        connection.UserID = prompter.AskRequired("Benutzer", connection.UserID);

        // A password must not go to another server or user
        if (connection.Server != server || connection.UserID != user)
        {
            connection.Password = "";
        }

        if (prompter.AskSecret("Passwort", connection.Password.Length > 0) is { } password)
        {
            connection.Password = password;
        }
    }

    private static string? Port(string value) =>
        ushort.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port > 0
            ? null
            : "Ein Port ist eine Zahl von 1 bis 65535.";
}
