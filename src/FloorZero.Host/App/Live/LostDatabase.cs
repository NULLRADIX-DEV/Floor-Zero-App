namespace FloorZero.Host.App.Live;

internal static class LostDatabase
{
    // Without a last read the window shows nothing whose age matters
    public static string Tell(DateTimeOffset? lastRead, DateTimeOffset now)
    {
        var state = lastRead is { } read ? $"Du siehst den Stand {From(read, now)}. " : "";
        return $"Die Datenbank antwortet nicht. {state}Laufende Arbeit geht weiter, Neues startet erst mit Verbindung.";
    }

    private static string From(DateTimeOffset read, DateTimeOffset now) => (now.Date - read.Date).Days switch
    {
        0 => $"von {read:HH:mm}",
        1 => $"von gestern {read:HH:mm}",
        _ => $"vom {read:dd.MM.}, {read:HH:mm}",
    };
}
