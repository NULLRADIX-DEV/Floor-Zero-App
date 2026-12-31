using System.Security.Cryptography;
using System.Text;
using FloorZero.Core;

namespace FloorZero.Engine;

// DPAPI for the current user
public static class ProtectedFile
{
    public static void Save(string path, string value)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Secrets can only be stored on Windows");
        }

        var plain = Encoding.UTF8.GetBytes(value);
        try
        {
            AtomicFile.Write(path, ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    public static string? Read(string path)
    {
        if (!OperatingSystem.IsWindows() || !File.Exists(path))
        {
            return null;
        }

        var plain = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
        try
        {
            return Encoding.UTF8.GetString(plain);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }
}
