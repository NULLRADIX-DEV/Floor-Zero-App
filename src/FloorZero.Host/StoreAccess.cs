using System.Security.Cryptography;
using FloorZero.Core;

namespace FloorZero.Host;

// Turns file and protection errors into a message with the next step
internal static class StoreAccess
{
    public static T Read<T>(Func<T> read) => Run(read, "Lesen aus", "");

    public static void Write(Action write) => Run(
        () =>
        {
            write();
            return true;
        },
        "Speichern in", " Verbindung oder API-Schlüssel können schon gespeichert sein.");

    private static T Run<T>(Func<T> action, string what, string note)
    {
        try
        {
            return action();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
        {
            throw new HostException(
                $"{what} {FloorZeroPaths.Home} ging nicht. Bitte prüfen, ob eine Datei dort schreibgeschützt oder offen ist, "
                + $"dann floorzero setup neu ausführen.{note}");
        }
    }
}
