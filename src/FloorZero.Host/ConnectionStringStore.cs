using System.Security.Cryptography;
using FloorZero.Core;
using FloorZero.Engine;
using MySqlConnector;

namespace FloorZero.Host;

public class ConnectionStringStore
{
    private const string Invalid = "Die gespeicherte Datenbankverbindung ist ungültig, bitte mit floorzero setup neu eingeben.";

    private static string FilePath => Path.Combine(FloorZeroPaths.Home, "database.bin");

    public virtual void Save(string connectionString)
    {
        try
        {
            ProtectedFile.Save(FilePath, connectionString);
        }
        catch (PlatformNotSupportedException)
        {
            throw new HostException("Die Datenbankverbindung lässt sich nur unter Windows speichern.");
        }
    }

    public virtual string? Read() => StoreAccess.Read(() =>
    {
        try
        {
            return ProtectedFile.Read(FilePath);
        }
        catch (CryptographicException)
        {
            throw new HostException(Invalid);
        }
    });

    // The parser message can hold a piece of the password
    public static MySqlConnectionStringBuilder Parse(string connectionString)
    {
        try
        {
            return new MySqlConnectionStringBuilder(connectionString);
        }
        catch (Exception)
        {
            throw new HostException(Invalid);
        }
    }
}
