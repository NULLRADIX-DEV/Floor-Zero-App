using System.Text;
using FloorZero.Engine;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class ProtectedFileTests : IDisposable
{
    private const string Value = "invented-value-0123456789";

    private readonly TempFolder _folder = new();

    private string FilePath => Path.Combine(_folder.Path, "sub", "value.bin");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Saved_value_is_read_back_and_not_stored_in_clear()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Stored with the Windows data protection");

        ProtectedFile.Save(FilePath, Value);

        Assert.Equal(Value, ProtectedFile.Read(FilePath));
        var bytes = File.ReadAllBytes(FilePath);
        Assert.DoesNotContain(Value, Encoding.UTF8.GetString(bytes));
        Assert.DoesNotContain(Value, Encoding.Unicode.GetString(bytes));
    }

    [Fact]
    public void Missing_file_reads_as_nothing() => Assert.Null(ProtectedFile.Read(FilePath));

    [Fact]
    public void Saving_outside_windows_is_not_supported_and_writes_nothing()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows stores the value");

        var error = Assert.Throws<PlatformNotSupportedException>(() => ProtectedFile.Save(FilePath, Value));

        Assert.DoesNotContain(Value, error.ToString());
        Assert.False(File.Exists(FilePath));
    }
}
