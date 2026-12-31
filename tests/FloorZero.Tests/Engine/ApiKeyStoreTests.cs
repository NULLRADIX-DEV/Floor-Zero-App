using System.Text;
using FloorZero.Engine.Accounts;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

[Collection(typeof(EnvironmentCollection))]
public sealed class ApiKeyStoreTests : IDisposable
{
    private const string Key = "sk-ant-test-0123456789";

    private readonly TempFolder _home = new();
    private readonly string? _originalHome = Environment.GetEnvironmentVariable("FLOORZERO_HOME");

    public ApiKeyStoreTests() => Environment.SetEnvironmentVariable("FLOORZERO_HOME", _home.Path);

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("FLOORZERO_HOME", _originalHome);
        _home.Dispose();
    }

    [Fact]
    public void Saved_key_is_read_back()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Stored with the Windows data protection");
        var store = new ApiKeyStore();

        store.Save(Key);

        Assert.Equal(Key, store.Read());
    }

    [Fact]
    public void File_does_not_contain_the_key()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Stored with the Windows data protection");

        new ApiKeyStore().Save(Key);

        var bytes = File.ReadAllBytes(Path.Combine(_home.Path, "api-key.bin"));
        Assert.DoesNotContain(Key, Encoding.UTF8.GetString(bytes));
        Assert.DoesNotContain(Key, Encoding.Unicode.GetString(bytes));
    }

    [Fact]
    public void Empty_key_is_refused_without_a_file()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Stored with the Windows data protection");

        Assert.Throws<ArgumentException>(() => new ApiKeyStore().Save("  "));

        Assert.False(File.Exists(Path.Combine(_home.Path, "api-key.bin")));
    }

    [Fact]
    public void Key_is_protected_for_the_current_user_only()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Stored with the Windows data protection");

        new ApiKeyStore().Save(Key);

        // The blob header holds the flags after version, provider, key version and key id
        var flags = BitConverter.ToUInt32(File.ReadAllBytes(Path.Combine(_home.Path, "api-key.bin")), 40);
        Assert.Equal(0u, flags & 0x4);
    }

    [Fact]
    public void Removed_key_is_gone()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Stored with the Windows data protection");
        var store = new ApiKeyStore();
        store.Save(Key);

        store.Remove();

        Assert.Null(store.Read());
    }

    [Fact]
    public void Missing_file_reads_as_no_key()
    {
        Assert.Null(new ApiKeyStore().Read());
    }

    [Fact]
    public void Saving_outside_windows_is_not_supported_and_names_no_key()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows stores the key");

        var exception = Assert.Throws<PlatformNotSupportedException>(() => new ApiKeyStore().Save(Key));

        Assert.DoesNotContain(Key, exception.ToString());
        Assert.Null(new ApiKeyStore().Read());
    }

    [Fact]
    public void ToString_names_no_key()
    {
        var store = new ApiKeyStore();
        if (OperatingSystem.IsWindows())
        {
            store.Save(Key);
        }

        Assert.DoesNotContain(Key, store.ToString());
    }
}
