using FloorZero.Data;
using FloorZero.Host;
using FloorZero.Host.App;
using FloorZero.Host.App.Contracts;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.App;

public sealed class AppStateTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly OpenedHost _opened = new(SettingsSamples.Create(), new Database("Server=db.example.org"));
    private readonly AppState _state;
    private int _changes;

    public AppStateTests()
    {
        _state = new AppState(_time);
        _state.Changed += () => _changes++;
    }

    [Fact]
    public void Begins_with_starting()
    {
        Assert.Equal(new HostView("host", HostPhase.Starting, "", _time.GetUtcNow(), "", Motion: true, NeedsApply: false), _state.Host);
        Assert.Throws<HostException>(() => _state.Opened);
    }

    [Fact]
    public void Ready_gives_the_opened_host_and_names_the_device()
    {
        _time.Advance(TimeSpan.FromSeconds(5));

        _state.Set(HostPhase.Ready, opened: _opened);

        Assert.Same(_opened, _state.Opened);
        Assert.Equal(new HostView("host", HostPhase.Ready, "", _time.GetUtcNow(), "desk", Motion: true, NeedsApply: false), _state.Host);
        Assert.Equal(1, _changes);
    }

    [Fact]
    public void Lost_database_keeps_the_opened_host_until_it_returns()
    {
        _state.Set(HostPhase.Ready, opened: _opened);

        _state.Set(HostPhase.NoDatabase, "Die Datenbank antwortet nicht.");
        Assert.Same(_opened, _state.Opened);

        _state.Set(HostPhase.Ready);
        Assert.Same(_opened, _state.Opened);
        Assert.Equal("", _state.Host.Message);
    }

    [Theory]
    [InlineData(HostPhase.Starting)]
    [InlineData(HostPhase.NeedsSetup)]
    [InlineData(HostPhase.NeedsUpdate)]
    [InlineData(HostPhase.Blocked)]
    public void Host_that_is_not_ready_gives_nothing_out(HostPhase phase)
    {
        _state.Set(HostPhase.Ready, opened: _opened);

        _state.Set(phase, "Bitte Floor Zero aktualisieren.");

        Assert.Equal("Bitte Floor Zero aktualisieren.", Assert.Throws<HostException>(() => _state.Opened).Message);
    }

    [Fact]
    public void Same_state_again_changes_nothing()
    {
        _state.Set(HostPhase.NoDatabase, "weg");
        var since = _state.Host.Since;
        _time.Advance(TimeSpan.FromMinutes(1));

        _state.Set(HostPhase.NoDatabase, "weg");
        Assert.Equal(1, _changes);

        _state.Set(HostPhase.NoDatabase, "noch immer weg");
        Assert.Equal(2, _changes);
        Assert.Equal(since, _state.Host.Since);
    }

    [Fact]
    public void Change_from_another_phase_is_left_out()
    {
        _state.Set(HostPhase.NeedsUpdate, "alt");

        _state.Set(HostPhase.NoDatabase, "weg", onlyFrom: [HostPhase.Ready, HostPhase.NoDatabase]);
        Assert.Equal((HostPhase.NeedsUpdate, "alt", 1), (_state.Host.Phase, _state.Host.Message, _changes));

        _state.Set(HostPhase.Ready, onlyFrom: [HostPhase.NeedsUpdate]);
        Assert.Equal((HostPhase.Ready, "", 2), (_state.Host.Phase, _state.Host.Message, _changes));
    }
}
