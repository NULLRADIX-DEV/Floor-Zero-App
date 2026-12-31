using FloorZero.Core;

namespace FloorZero.Engine.Accounts;

public class ApiKeyStore
{
    private const string FileName = "api-key.bin";

    private static string FilePath => Path.Combine(FloorZeroPaths.Home, FileName);

    public virtual void Remove()
    {
        if (File.Exists(FilePath))
        {
            File.Delete(FilePath);
        }
    }

    public virtual void Save(string key)
    {
        if (OperatingSystem.IsWindows() && string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("The API key is empty", nameof(key));
        }

        ProtectedFile.Save(FilePath, key);
    }

    public virtual string? Read() => ProtectedFile.Read(FilePath);
}
