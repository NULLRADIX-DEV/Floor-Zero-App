using FloorZero.Core;
using FloorZero.Core.Sessions;
using FloorZero.Engine.Accounts;
using FloorZero.Engine.Claude;
using FloorZero.Host;
using FloorZero.Host.Sessions;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Host.Sessions;

[Collection(typeof(EnvironmentCollection))]
public sealed class SessionFileTests : IDisposable
{
    private readonly FloorZeroHome _home = new();
    private readonly Guid _session = Guid.NewGuid();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void New_session_has_no_file()
    {
        var file = SessionFile.Open(_session);

        Assert.False(file.Exists);
        Assert.Empty(file.Unread);
        Assert.Null(file.ClaudeSessionId);
        Assert.Null(file.Ending);
    }

    [Fact]
    public void Everything_is_there_again_after_a_restart()
    {
        var file = SessionFile.Open(_session);
        var first = file.Add("eins");
        file.Add("zwei");
        file.KeepEnding(new StoredEnding(SessionEnding.Held, "Grund"));
        file.Read(first, "claude-1");

        var again = SessionFile.Open(_session);

        Assert.True(again.Exists);
        Assert.Equal(["zwei"], again.Unread.Select(line => line.Text));
        Assert.Equal("claude-1", again.ClaudeSessionId);
        Assert.Equal(new StoredEnding(SessionEnding.Held, "Grund"), again.Ending);
    }

    [Fact]
    public void Line_is_on_disk_as_soon_as_it_is_added()
    {
        SessionFile.Open(_session).Add("eins");

        Assert.Contains("eins", File.ReadAllText(Path.Combine(FloorZeroPaths.Sessions, $"{_session:N}.json")));
    }

    [Fact]
    public void Secret_is_not_written()
    {
        var secret = TestSecret.GitHubToken();

        SessionFile.Open(_session).Add($"Key {secret}");

        Assert.DoesNotContain(secret, File.ReadAllText(Path.Combine(FloorZeroPaths.Sessions, $"{_session:N}.json")));
    }

    [Fact]
    public void Broken_file_stops_with_a_message()
    {
        Directory.CreateDirectory(FloorZeroPaths.Sessions);
        File.WriteAllText(Path.Combine(FloorZeroPaths.Sessions, $"{_session:N}.json"), "{ broken");

        Assert.Throws<HostException>(() => SessionFile.Open(_session));
    }

    [Fact]
    public void Ending_is_stored_by_name()
    {
        SessionFile.Open(_session).KeepEnding(new StoredEnding(SessionEnding.Held, "Grund"));

        Assert.Contains("\"Held\"", File.ReadAllText(Path.Combine(FloorZeroPaths.Sessions, $"{_session:N}.json")));
    }

    [Fact]
    public async Task Line_that_cannot_be_stored_does_not_end_the_reading()
    {
        // A folder where the file belongs: every write fails
        Directory.CreateDirectory(Path.Combine(FloorZeroPaths.Sessions, $"{_session:N}.json"));
        var error = new StringWriter();
        var input = new CeoInput(new StringReader("eins\nzwei\n"), SessionFile.Open(_session), error);
        var runner = new SessionRunner(
            new SignedInAccount(SettingsSamples.Create().Account, TimeProvider.System), ClaudeSession.StartAsync, new FixedKeyStore(null),
            TimeProvider.System);

        await input.ForwardAsync(runner);

        Assert.Equal(2, error.ToString().Split("nicht gespeichert").Length - 1);
    }

    [Fact]
    public void Session_is_locked_once()
    {
        using var held = SessionLock.TryTake(_session);

        Assert.NotNull(held);
        Assert.Null(SessionLock.TryTake(_session));
        Assert.True(SessionLock.IsHeld(_session));
        held.Dispose();
        Assert.False(SessionLock.IsHeld(_session));
    }
}
