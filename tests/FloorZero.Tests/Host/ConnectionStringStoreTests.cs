using FloorZero.Host;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Host;

[Collection(typeof(EnvironmentCollection))]
public sealed class ConnectionStringStoreTests : IDisposable
{
    private const string Connection = "Server=db.example.org;User ID=floor;Password=invented-secret;Database=floor";

    private readonly FloorZeroHome _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Saved_connection_is_read_back()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Stored with the Windows data protection");

        new ConnectionStringStore().Save(Connection);

        Assert.Equal(Connection, new ConnectionStringStore().Read());
    }

    [Fact]
    public void Missing_file_reads_as_no_connection() => Assert.Null(new ConnectionStringStore().Read());

    [Fact]
    public void Unreadable_file_is_invalid_without_details()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Stored with the Windows data protection");
        File.WriteAllText(Path.Combine(_home.Path, "database.bin"), "no protected data");

        var error = Assert.Throws<HostException>(() => new ConnectionStringStore().Read());

        Assert.Contains("ungültig", error.Message);
        Assert.Null(error.InnerException);
    }

    [Fact]
    public void Saving_outside_windows_is_an_error_in_german()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows stores the connection");

        var error = Assert.Throws<HostException>(() => new ConnectionStringStore().Save(Connection));

        Assert.Contains("Windows", error.Message);
        Assert.DoesNotContain("invented-secret", error.ToString());
    }

    [Theory]
    [InlineData("Server=db.example.org;invented-secret")]
    [InlineData("Server=db.example.org;Port=invented-secret")]
    [InlineData("invented-secret=1")]
    public void Database_of_an_unreadable_string_is_invalid_without_details(string connection)
    {
        var error = Assert.Throws<HostException>(() => ConnectionStringStore.Parse(connection));

        Assert.Contains("ungültig", error.Message);
        Assert.DoesNotContain("invented-secret", error.ToString());
    }
}
