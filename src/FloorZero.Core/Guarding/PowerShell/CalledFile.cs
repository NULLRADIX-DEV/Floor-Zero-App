using System.Security.Cryptography;
using System.Text;

namespace FloorZero.Core.Guarding;

public sealed record CalledFile(string Path, string ContentHash, string? Script)
{
    public const long MaxBytes = 64 * 1024 * 1024;

    internal static readonly string[] Scripts = [".ps1", ".psm1", ".psd1", ".cmd", ".bat", ".py", ".pyw", ".js", ".mjs", ".cjs", ".ts", ".sh", ".vbs", ".wsf", ".rb", ".pl", ".php", ".cs", ".csx"];

    // They run too, but hold no text
    private static readonly string[] Libraries = [".jar", ".dll"];

    internal static bool IsStartable(string word) =>
        Scripts.Concat(Libraries).Any(ending => word.EndsWith(ending, StringComparison.OrdinalIgnoreCase));

    internal static CalledFile Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length > MaxBytes) throw new UnclearException($"Die Datei {System.IO.Path.GetFileName(path)} ist zu groß");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        var ending = System.IO.Path.GetExtension(path);
        var script = ending.Length == 0 || Scripts.Contains(ending, StringComparer.OrdinalIgnoreCase) ? Decode(bytes) : null;
        return new CalledFile(path, Convert.ToHexStringLower(SHA256.HashData(bytes)), script);
    }

    // PowerShell scripts are often UTF-16
    private static string Decode(byte[] bytes)
    {
        using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}
