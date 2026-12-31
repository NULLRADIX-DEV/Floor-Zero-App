using System.Collections.Concurrent;
using FloorZero.Data;
using FloorZero.Host;
using FloorZero.Host.App;
using FloorZero.Host.App.Contracts;
using FloorZero.Host.App.Live;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.App.Live;

public sealed class LivePumpTests : IAsyncDisposable
{
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);
    private static readonly SampleDatabaseException Gone = new("no answer from db.example.org");

    // Noon on the clock of the test, so that no jump in time crosses midnight by chance
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 12, 30, 12, 0, 0, ManualTimeProvider.LocalOffset).ToUniversalTime());
    private readonly AppState _state;
    private readonly ScriptedSource _people = new ScriptedSource("people").Shows(new Note("ada", "free"));
    private readonly ScriptedSource _orders = new("orders");
    private readonly ConcurrentQueue<string> _reports = [];
    private readonly ConcurrentQueue<HostPhase> _phases = [];
    private LivePump _pump = null!;
    private LiveWindow _window = null!;
    private int _epochs;
    private LiveLog _log = new();
    private Action<string>? _report;
    private Func<int, ILiveSource[]>? _sourcesOfEpoch;

    public LivePumpTests()
    {
        _state = new AppState(_time);
        _state.Set(HostPhase.Ready, opened: new OpenedHost(SettingsSamples.Create(), new Database("Server=db.example.org")));

        // Before the pump listens, so no phase is over before it is noted
        _state.Changed += () => _phases.Enqueue(_state.Host.Phase);
    }

    public async ValueTask DisposeAsync()
    {
        await _window.DisposeAsync();
        await _pump.DisposeAsync();
    }

    [Fact]
    public async Task Every_second_brings_what_changed()
    {
        await StartAsync(_people);
        Assert.Equal(new Note("ada", "free"), Assert.Single((await _window.NextChangeAsync()).Items));

        _people.Shows(new Note("ada", "writes"), new Note("bob", "free"));
        await SecondAsync();
        Assert.Equal([new Note("ada", "writes"), new Note("bob", "free")], (await _window.NextChangeAsync()).Items);

        await SecondAsync();
        _people.Shows(new Note("bob", "free"));
        await SecondAsync();
        var gone = await _window.NextChangeAsync();
        Assert.Equal((0, "ada"), (gone.Items.Count, Assert.Single(gone.Removed!)));
    }

    [Fact]
    public async Task Section_that_stays_empty_is_told_once()
    {
        var log = new ScriptedSource("log", keeps: false);
        await StartAsync(_orders, log);

        var empty = await _window.NextChangeAsync();
        Assert.Equal(("orders", 0, 0), (empty.Name, empty.Items.Count, empty.Removed!.Count));

        await SecondAsync();
        await SecondAsync();
        _orders.Shows(new Note("1", "open"));
        await SecondAsync();
        Assert.Equal(new Note("1", "open"), Assert.Single((await _window.NextChangeAsync()).Items));
        await using var late = new LiveWindow(_pump.Follow);
        Assert.Equal("orders", Assert.Single((await late.NextAsync()).Changes).Name);
    }

    [Fact]
    public async Task Section_that_could_not_be_read_is_not_told()
    {
        var alarm = new ScriptedSource("alarm", needsDatabase: false);
        _people.Fails(Gone);
        _orders.Fails(Gone);
        await StartAsync(_people, _orders, alarm);

        Assert.Equal("alarm", (await _window.NextChangeAsync()).Name);
        await RoundAsync(_people);
        await using var late = new LiveWindow(_pump.Follow);
        Assert.Equal("alarm", Assert.Single((await late.NextAsync()).Changes).Name);

        _people.Shows();
        _orders.Shows();
        var first = (await ChangeWithinAsync(5)).Name;
        Assert.Equal(["orders", "people"], new[] { first, (await _window.NextChangeAsync()).Name }.Order());
    }

    [Fact]
    public async Task Entry_of_a_flow_is_sent_once_and_never_taken_back()
    {
        var log = new ScriptedSource("log", keeps: false).Shows(new Note("1", "line"));
        await StartAsync(log);
        await _window.NextChangeAsync();

        await SecondAsync();
        log.Shows();
        await SecondAsync();
        log.Shows(new Note("2", "line"));
        await SecondAsync();
        await _window.NextChangeAsync();

        Assert.Equal([new Note("1", "line"), new Note("2", "line")], _window.Flowed);
        await using var late = new LiveWindow(_pump.Follow);
        Assert.Empty((await late.NextAsync()).Changes);
    }

    [Fact]
    public async Task One_failing_source_does_not_stop_the_others()
    {
        _orders.Fails(new InvalidOperationException("password of db.example.org"));
        await StartAsync(_orders, _people);

        Assert.Equal("people", (await _window.NextChangeAsync()).Name);
        await SecondAsync();
        await SecondAsync();

        var report = Assert.Single(_reports);
        Assert.Contains("orders", report);
        Assert.Contains(nameof(InvalidOperationException), report);
        Assert.DoesNotContain("password", report);
        Assert.Equal(HostPhase.Ready, _state.Host.Phase);

        _orders.Shows(new Note("1", "open"));
        await SecondAsync();
        Assert.Equal("orders", (await _window.NextChangeAsync()).Name);
        await PassAsync(TimeSpan.FromMinutes(1));
        _orders.Fails(new OperationCanceledException());
        await SecondAsync();
        await SecondAsync();
        Assert.Equal(2, _reports.Count);
    }

    [Fact]
    public async Task Lost_database_is_told_once_and_state_stays()
    {
        await StartAsync(new HostSection(_state), _people);
        await _window.NextChangeAsync();
        await _window.NextChangeAsync();
        var since = _time.GetLocalNow();

        _people.Fails(Gone);
        await SettledAsync();
        _time.Advance(TimeSpan.FromHours(3));
        var lost = Assert.IsType<HostView>(Assert.Single((await _window.NextChangeAsync()).Items));

        Assert.Equal(HostPhase.NoDatabase, lost.Phase);
        Assert.Equal($"Die Datenbank antwortet nicht. Du siehst den Stand von {since:HH:mm}. "
            + "Laufende Arbeit geht weiter, Neues startet erst mit Verbindung.", lost.Message);
        await using var late = new LiveWindow(_pump.Follow);
        await late.NextAsync();
        Assert.Equal([lost, new Note("ada", "free")], late.Items.Values);

        for (var round = 0; round < 5; round++) await RoundAsync(_people);
        _people.Shows(new Note("ada", "free"));
        var back = Assert.IsType<HostView>(Assert.Single((await ChangeWithinAsync(5)).Items));

        Assert.Equal((HostPhase.Ready, ""), (back.Phase, back.Message));
        Assert.Equal(4, _window.Seq);
        Assert.Empty(_reports);
    }

    [Theory]
    [InlineData(1, "von gestern 12:00")]
    [InlineData(2, "vom 30.12., 12:00")]
    public async Task Old_state_names_its_day(int days, string text)
    {
        await StartAsync(new HostSection(_state), _people);
        await _window.NextChangeAsync();
        await _window.NextChangeAsync();

        _people.Fails(Gone);
        await SettledAsync();
        _time.Advance(TimeSpan.FromDays(days));

        var lost = Assert.IsType<HostView>(Assert.Single((await _window.NextChangeAsync()).Items));
        Assert.Contains($"Du siehst den Stand {text}.", lost.Message);
    }

    [Fact]
    public async Task State_is_as_old_as_the_beginning_of_its_round()
    {
        var waiting = new TaskCompletionSource();
        _time.Advance(TimeSpan.FromSeconds(59));
        _people.Waits(waiting.Task);
        await StartAsync(new HostSection(_state), _people);
        await AskingAsync();
        _time.Advance(2 * Second);
        _people.Fails(Gone);
        waiting.SetResult();

        await Wait.UntilAsync(() => _state.Host.Phase == HostPhase.NoDatabase);
        Assert.Contains("Du siehst den Stand von 12:00.", _state.Host.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Phase_that_changes_during_a_round_stays(bool answers)
    {
        var alarm = new ScriptedSource("alarm", needsDatabase: false);
        var waiting = new TaskCompletionSource();
        await StartAsync(alarm, _people.Waits(waiting.Task));
        await Wait.UntilAsync(() => _people.Reads == 1);

        _state.Set(HostPhase.NeedsUpdate, "alt");
        if (answers) waiting.SetResult();
        else waiting.SetException(Gone);
        await RoundAsync(alarm);
        await RoundAsync(alarm);

        Assert.Equal((HostPhase.NeedsUpdate, "alt"), (_state.Host.Phase, _state.Host.Message));
    }

    [Fact]
    public async Task Database_that_was_never_there_has_no_state_to_name()
    {
        _people.Fails(Gone);
        await StartAsync(new HostSection(_state), _people);
        await _window.NextChangeAsync();

        var lost = Assert.IsType<HostView>(Assert.Single((await _window.NextChangeAsync()).Items));

        Assert.Equal("Die Datenbank antwortet nicht. Laufende Arbeit geht weiter, Neues startet erst mit Verbindung.", lost.Message);
    }

    [Fact]
    public async Task Returning_database_sends_what_was_missed()
    {
        var log = new ScriptedSource("log", keeps: false);
        await StartAsync(_people, _orders, log);
        await _window.NextChangeAsync();
        await _window.NextChangeAsync();
        _people.Fails(Gone);
        await RoundAsync(_people);
        await Wait.UntilAsync(() => _state.Host.Phase == HostPhase.NoDatabase);

        _people.Shows(new Note("bob", "free"));
        _orders.Shows(new Note("1", "open"));
        log.Shows(new Note("7", "line"));
        var changes = new[] { await ChangeWithinAsync(5), await _window.NextChangeAsync(), await _window.NextChangeAsync() };

        Assert.Equal("ada", Assert.Single(Assert.Single(changes, change => change.Name == "people").Removed!));
        Assert.Equal(["orders/1", "people/bob"], _window.Items.Keys);
        Assert.Equal(new Note("7", "line"), Assert.Single(_window.Flowed));
        await Wait.UntilAsync(() => _state.Host.Phase == HostPhase.Ready);
    }

    [Fact]
    public async Task Query_that_hangs_is_told_after_three_seconds_and_holds_up_nothing_else()
    {
        var alarm = new ScriptedSource("alarm", needsDatabase: false).Shows(new Note("alarm", "calm"));
        var silence = new TaskCompletionSource();
        await StartAsync(new HostSection(_state), alarm, _people);
        for (var change = 0; change < 3; change++) await _window.NextChangeAsync();
        _people.Ignores(silence.Task);
        await RoundAsync(_people);
        var reads = _people.Reads;

        alarm.Shows(new Note("alarm", "stopped"));
        _pump.Wake();
        Assert.Equal(new Note("alarm", "stopped"), Assert.Single((await _window.NextChangeAsync()).Items));
        _time.Advance(TimeSpan.FromSeconds(2.9));
        Assert.Equal(HostPhase.Ready, _state.Host.Phase);
        _time.Advance(TimeSpan.FromSeconds(0.1));

        Assert.Equal(HostPhase.NoDatabase, Assert.IsType<HostView>(Assert.Single((await _window.NextChangeAsync()).Items)).Phase);
        for (var round = 0; round < 5; round++) await RoundAsync(alarm);
        alarm.Shows(new Note("alarm", "calm"));
        _pump.Wake();
        Assert.Equal(new Note("alarm", "calm"), Assert.Single((await _window.NextChangeAsync()).Items));
        Assert.Equal((reads, 0), (_people.Reads, _reports.Count));
        silence.SetResult();
    }

    [Fact]
    public async Task Query_that_hangs_is_cancelled()
    {
        await StartAsync(_people);
        await _window.NextChangeAsync();
        _people.Waits(new TaskCompletionSource().Task);
        await RoundAsync(_people);
        var reads = _people.Reads;

        _people.Shows(new Note("ada", "writes"));
        await LimitAsync();

        Assert.Equal(new Note("ada", "writes"), Assert.Single((await ChangeWithinAsync(5)).Items));
        Assert.True(_people.Reads > reads);
    }

    [Fact]
    public async Task One_slow_round_does_not_flicker()
    {
        var phases = new List<HostPhase>();
        var slow = new TaskCompletionSource();
        await StartAsync(_people);
        await _window.NextChangeAsync();
        _state.Changed += () => phases.Add(_state.Host.Phase);
        _people.Ignores(slow.Task, new Note("ada", "free"));
        await RoundAsync(_people);

        await LimitAsync();
        _people.Shows(new Note("ada", "free"));
        _time.Advance(Second);
        slow.SetResult();
        for (var round = 0; round < 10; round++) await RoundAsync(_people);

        await Wait.UntilAsync(() => _state.Host.Phase == HostPhase.Ready);
        Assert.Equal([HostPhase.NoDatabase, HostPhase.Ready], phases);
    }

    [Fact]
    public async Task Database_lost_by_a_source_that_needs_none_does_not_flicker()
    {
        var phases = new List<HostPhase>();
        _state.Changed += () => phases.Add(_state.Host.Phase);
        var alarm = new ScriptedSource("alarm", needsDatabase: false).Fails(Gone);
        await StartAsync(alarm, _people);

        for (var round = 0; round < 5; round++) await RoundAsync(alarm);

        Assert.Equal([HostPhase.NoDatabase], phases);
        Assert.Equal(0, _people.Reads);
    }

    [Fact]
    public async Task Entry_of_a_flow_that_came_too_late_is_not_lost()
    {
        var log = new ScriptedSource("log", keeps: false);
        var slow = new TaskCompletionSource();
        await StartAsync(log.Ignores(slow.Task, new Note("1", "line")));
        await LimitAsync();

        log.Shows(new Note("2", "line"));
        slow.SetResult();
        await ChangeWithinAsync(5);
        await _window.NextChangeAsync();

        Assert.Equal([new Note("1", "line"), new Note("2", "line")], _window.Flowed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Section_that_keeps_failing_is_taken_back(bool needsDatabase)
    {
        var plans = new ScriptedSource("plans", needsDatabase: needsDatabase).Shows(new Note("1", "waits"));
        await StartAsync(plans);
        await _window.NextChangeAsync();
        plans.Fails(new InvalidOperationException());
        await SecondAsync();
        await PassAsync(TimeSpan.FromSeconds(29));
        await using var early = new LiveWindow(_pump.Follow);
        Assert.Equal("plans", Assert.Single((await early.NextAsync()).Changes).Name);

        await SecondAsync();
        Assert.Null((await _window.NextChangeAsync()).Removed);
        await using var late = new LiveWindow(_pump.Follow);
        Assert.Empty((await late.NextAsync()).Changes);
        await PassAsync(TimeSpan.FromMinutes(1));

        plans.Shows(new Note("1", "waits"));
        await SecondAsync();
        Assert.Equal(new Note("1", "waits"), Assert.Single((await _window.NextChangeAsync()).Items));
        Assert.Equal(3, _window.Seq);
    }

    [Fact]
    public async Task Flow_that_keeps_failing_is_told_and_told_again_when_it_runs()
    {
        var log = new ScriptedSource("log", keeps: false, needsDatabase: false).Shows(new Note("1", "line"));
        await StartAsync(log);
        await _window.NextChangeAsync();

        log.Fails(new InvalidOperationException());
        var still = await ChangeWithinAsync(40);
        log.Shows();
        var again = await ChangeWithinAsync(5);

        Assert.Equal(("log", null), (still.Name, still.Removed));
        Assert.Equal(("log", 0, 0), (again.Name, again.Items.Count, again.Removed!.Count));
    }

    [Fact]
    public async Task Failure_that_ends_in_time_takes_nothing_back()
    {
        await StartAsync(_people);
        await _window.NextChangeAsync();
        for (var time = 0; time < 3; time++)
        {
            _people.Fails(new InvalidOperationException());
            await SecondAsync();
            await PassAsync(TimeSpan.FromSeconds(20));
            _people.Shows(new Note("ada", $"{time}"));
            await SecondAsync();
            Assert.Equal(new Note("ada", $"{time}"), Assert.Single((await _window.NextChangeAsync()).Items));
        }
    }

    [Fact]
    public async Task One_lost_answer_is_told_and_the_other_sources_are_asked_all_the_same()
    {
        var alarm = new ScriptedSource("alarm", needsDatabase: false).Shows(new Note("alarm", "calm"));
        await StartAsync(_people.Fails(Gone), _orders, alarm);

        await RoundAsync(_people);
        alarm.Shows(new Note("alarm", "stopped"));

        await Wait.UntilAsync(() => _phases.Contains(HostPhase.NoDatabase));
        await Wait.UntilAsync(() => _orders.Reads > 0);
    }

    [Theory]
    [InlineData(HostPhase.Starting)]
    [InlineData(HostPhase.NeedsSetup)]
    [InlineData(HostPhase.NeedsUpdate)]
    [InlineData(HostPhase.Blocked)]
    public async Task Before_the_host_is_ready_only_sources_without_a_database_are_read(HostPhase phase)
    {
        _state.Set(phase, "Bitte Floor Zero aktualisieren.");
        var alarm = new ScriptedSource("alarm", needsDatabase: false).Shows(new Note("alarm", "calm"));
        await StartAsync(_people, alarm);

        Assert.Equal("alarm", (await _window.NextChangeAsync()).Name);
        alarm.Fails(Gone);
        await RoundAsync(alarm);
        alarm.Shows();
        await RoundAsync(alarm);
        await RoundAsync(alarm);

        Assert.Equal(0, _people.Reads);
        Assert.Empty(_reports);
        Assert.Equal((phase, "Bitte Floor Zero aktualisieren."), (_state.Host.Phase, _state.Host.Message));
    }

    [Fact]
    public async Task Round_that_read_no_database_does_not_bring_it_back()
    {
        _state.Set(HostPhase.NoDatabase, "weg");
        var alarm = new ScriptedSource("alarm", needsDatabase: false);
        await StartAsync(alarm, _people.Fails(new InvalidOperationException()));

        await RoundAsync(alarm);
        await RoundAsync(alarm);
        Assert.Equal(HostPhase.NoDatabase, _state.Host.Phase);

        _people.Shows();
        await RoundAsync(alarm);
        await RoundAsync(alarm);
        Assert.Equal(HostPhase.Ready, _state.Host.Phase);
    }

    [Fact]
    public async Task Pump_rests_without_readers()
    {
        Start(_people);
        _pump.Wake();
        Assert.Equal((0, 0), (_people.Reads, _time.PendingTimers));

        await _window.NextAsync();
        await _window.NextChangeAsync();
        await SettledAsync();
        var (epoch, reads) = (_window.Epoch, _people.Reads);
        await _window.LeaveAsync();
        await PassAsync(TimeSpan.FromSeconds(299));
        Assert.Equal(reads + 1, _people.Reads);

        _time.Advance(Second);
        await Wait.UntilAsync(() => _epochs == 2);
        reads = _people.Reads;
        _people.Shows(new Note("bob", "free"));
        _pump.Wake();
        _time.Advance(TimeSpan.FromHours(1));
        Assert.Equal((reads, 0), (_people.Reads, _time.PendingTimers));

        var first = await _window.NextAsync();
        Assert.True(first.Fresh);
        Assert.Empty(first.Changes);
        Assert.NotEqual(epoch, first.Epoch);
        Assert.Equal(new Note("bob", "free"), Assert.Single((await _window.NextChangeAsync()).Items));
    }

    [Fact]
    public async Task Window_that_returns_in_time_goes_on_with_its_number()
    {
        await StartAsync(_people);
        await _window.NextChangeAsync();
        await _window.LeaveAsync();
        await PassAsync(TimeSpan.FromMinutes(4));
        _people.Shows(new Note("ada", "writes"));
        await SecondAsync();

        Assert.Equal(new Note("ada", "writes"), Assert.Single((await _window.NextChangeAsync()).Items));
        Assert.Equal(1, _window.FreshStarts);
        await PassAsync(TimeSpan.FromMinutes(4));
        await PassAsync(TimeSpan.FromMinutes(4));
        Assert.Equal(1, _epochs);

        await _window.LeaveAsync();
        await PassAsync(TimeSpan.FromMinutes(4));
        Assert.Equal(1, _epochs);
    }

    [Fact]
    public async Task Wake_reads_at_once()
    {
        await StartAsync(_people);
        await _window.NextChangeAsync();
        await SettledAsync();

        _people.Shows(new Note("ada", "writes"));
        _pump.Wake();

        Assert.Equal(new Note("ada", "writes"), Assert.Single((await _window.NextChangeAsync()).Items));
    }

    [Fact]
    public async Task Wake_during_a_round_is_not_lost()
    {
        var waiting = new TaskCompletionSource();
        _orders.Waits(waiting.Task);
        await StartAsync(_people, _orders);
        await _window.NextChangeAsync();
        await Wait.UntilAsync(() => _orders.Reads == 1);

        _people.Shows(new Note("ada", "writes"));
        _pump.Wake();
        waiting.SetResult();

        Assert.Equal("orders", (await _window.NextChangeAsync()).Name);
        Assert.Equal(new Note("ada", "writes"), Assert.Single((await _window.NextChangeAsync()).Items));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task End_does_not_wait_for_a_source_that_hangs(bool needsDatabase)
    {
        var hanging = new ScriptedSource("people", needsDatabase: needsDatabase).Waits(new TaskCompletionSource().Task);
        await StartAsync(hanging);
        await Wait.UntilAsync(() => hanging.Reads == 1);

        await _pump.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Empty(_reports);
        _pump.Wake();
        Assert.Equal(1, hanging.Reads);
    }

    [Fact]
    public async Task Report_that_throws_does_not_stop_the_pump()
    {
        var accounts = new ScriptedSource("accounts", needsDatabase: false);
        _report = _ => throw new IOException("no console");
        await StartAsync(accounts, _people);
        await _window.NextChangeAsync();
        await _window.NextChangeAsync();

        accounts.Fails(new InvalidOperationException());
        await SecondAsync();
        _people.Shows(new Note("ada", "writes"));
        await SecondAsync();

        Assert.Equal(new Note("ada", "writes"), Assert.Single((await _window.NextChangeAsync()).Items));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Round_that_fails_is_reported_and_followed_by_the_next(bool needsDatabase)
    {
        var source = new ScriptedSource("plans", needsDatabase: needsDatabase).Shows(new Note("1", "waits"));
        await StartAsync(source);
        await _window.NextChangeAsync();
        var throws = true;
        _state.Changed += () =>
        {
            if (!throws) return;
            throws = false;
            throw new InvalidOperationException("password of db.example.org");
        };

        source.Fails(Gone);
        await SecondAsync();
        source.Shows(new Note("1", "done"));

        Assert.Equal(new Note("1", "done"), Assert.Single((await ChangeWithinAsync(5)).Items));
        var report = Assert.Single(_reports);
        Assert.Contains(nameof(InvalidOperationException), report);
        Assert.DoesNotContain("password", report);
    }

    [Fact]
    public async Task Sources_that_cannot_be_made_are_made_again()
    {
        _sourcesOfEpoch = epoch => epoch is > 1 and < 5 ? throw new HostException("Broken part.") : [_people];
        await StartAsync();
        await _window.NextChangeAsync();
        await _window.LeaveAsync();
        await PassAsync(TimeSpan.FromSeconds(299));
        _time.Advance(Second);
        await Wait.UntilAsync(() => _epochs == 2);
        await SecondAsync();
        await SecondAsync();

        Assert.True((await _window.NextAsync()).Fresh);
        Assert.Equal("people", (await ChangeWithinAsync(5)).Name);
        Assert.Contains("Broken part.", Assert.Single(_reports));
    }

    [Fact]
    public async Task Source_without_a_database_that_hangs_fails_alone()
    {
        var accounts = new ScriptedSource("accounts", needsDatabase: false).Shows(new Note("a", "1"));
        await StartAsync(accounts, _people);
        await _window.NextChangeAsync();
        await _window.NextChangeAsync();
        accounts.Hangs();
        _people.Shows(new Note("ada", "writes"));
        await SettledAsync();
        _time.Advance(Second);
        await Wait.UntilAsync(() => accounts.Reads == 2 && _time.PendingTimers == 1);
        _time.Advance(3 * Second);

        Assert.Equal(new Note("ada", "writes"), Assert.Single((await _window.NextChangeAsync()).Items));
        for (var second = 0; second < 31; second++) await SecondAsync();
        var taken = await _window.NextChangeAsync();
        Assert.Equal(("accounts", null), (taken.Name, taken.Removed));
        Assert.Equal((2, HostPhase.Ready), (accounts.Reads, _state.Host.Phase));
        Assert.Single(_reports);
    }

    [Fact]
    public async Task Slow_database_is_not_told_as_lost()
    {
        var sources = Enumerable.Range(0, 5)
            .Select(i => new ScriptedSource($"s{i}").Answers(_time, TimeSpan.FromSeconds(1.5), new Note("1", "line")))
            .ToArray();
        await StartAsync(sources);
        await Wait.UntilAsync(() => sources.All(source => source.Reads == 1) && _time.PendingTimers == 11);

        _time.Advance(TimeSpan.FromSeconds(1.5));
        var names = new List<string>();
        foreach (var _ in sources) names.Add((await _window.NextChangeAsync()).Name);

        Assert.Equal(["s0", "s1", "s2", "s3", "s4"], names.Order());
        Assert.Empty(_phases);
    }

    [Fact]
    public async Task Slow_query_among_quick_ones_fails_alone()
    {
        _orders.Shows(new Note("1", "open"));
        await StartAsync(_orders, _people);
        await _window.NextChangeAsync();
        await _window.NextChangeAsync();

        await SettledAsync();
        var reads = _orders.Reads;
        _orders.Hangs();
        _people.Shows(new Note("ada", "writes"));
        _time.Advance(Second);
        await Wait.UntilAsync(() => _orders.Reads > reads && _time.PendingTimers == 2);
        Assert.Equal("people", (await _window.NextChangeAsync()).Name);
        _time.Advance(3 * Second);
        var taken = await ChangeWithinAsync(40);

        Assert.Equal(("orders", null), (taken.Name, taken.Removed));
        Assert.DoesNotContain(HostPhase.NoDatabase, _phases);
        Assert.Single(_reports);
    }

    [Fact]
    public async Task Database_that_answers_nobody_is_lost_after_three_seconds()
    {
        await StartAsync(_people.Hangs(), _orders.Hangs());
        await Wait.UntilAsync(() => _people.Reads == 1 && _orders.Reads == 1 && _time.PendingTimers == 3);

        _time.Advance(TimeSpan.FromSeconds(2.9));
        Assert.Empty(_phases);
        _time.Advance(TimeSpan.FromSeconds(0.1));

        await Wait.UntilAsync(() => _phases.Contains(HostPhase.NoDatabase));
    }

    [Fact]
    public async Task Own_sources_that_hang_do_not_add_up()
    {
        var hanging = new[] { "a", "b", "c" }.Select(name => new ScriptedSource(name, needsDatabase: false).Hangs()).ToArray();
        await StartAsync([.. hanging, _people]);
        await Wait.UntilAsync(() => hanging.All(source => source.Reads == 1) && _time.PendingTimers == 3);

        _time.Advance(3 * Second);

        await Wait.UntilAsync(() => _people.Reads == 1);
    }

    [Fact]
    public async Task Source_that_blocks_before_its_first_await_holds_up_nothing()
    {
        using var release = new ManualResetEventSlim();
        var files = new ScriptedSource("accounts", needsDatabase: false).Blocks(release);
        try
        {
            await StartAsync(files, _people.Shows(new Note("ada", "free")));
            await Wait.UntilAsync(() => files.Reads == 1 && _time.PendingTimers == 1);
            _time.Advance(3 * Second);

            Assert.Equal("people", (await _window.NextChangeAsync()).Name);
            await _pump.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }
        finally
        {
            release.Set();
        }
    }

    [Fact]
    public async Task New_epoch_waits_for_the_last_read_of_the_old_one()
    {
        await StartAsync(_people);
        await _window.NextChangeAsync();
        await _window.LeaveAsync();
        await PassAsync(TimeSpan.FromSeconds(298));
        var reads = _people.Reads;
        _people.Answers(_time, 2 * Second, new Note("ada", "old"));
        _time.Advance(Second);
        await Wait.UntilAsync(() => _people.Reads > reads && _time.PendingTimers == 3);
        _time.Advance(Second);
        await Wait.UntilAsync(() => _time.PendingTimers == 3);
        _people.Shows();
        _time.Advance(Second);
        await Wait.UntilAsync(() =>
        {
            if (_epochs == 1) _time.Advance(Second);
            return _epochs == 2;
        });

        var first = await _window.NextAsync();

        Assert.True(first.Fresh);
        Assert.Empty(first.Changes);
    }

    [Fact]
    public async Task End_waits_for_the_read_that_runs()
    {
        using var telling = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        await StartAsync(_people);
        await _window.NextChangeAsync();
        _state.Changed += () =>
        {
            telling.Set();
            release.Wait();
        };
        _people.Fails(Gone);
        await SettledAsync();
        _time.Advance(Second);
        await Wait.UntilAsync(() => telling.IsSet);

        var end = _pump.DisposeAsync().AsTask();
        await Task.Delay(100, TestContext.Current.CancellationToken);
        var endedEarly = end.IsCompleted;
        release.Set();
        await end.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.False(endedEarly);
    }

    [Fact]
    public async Task Statement_error_is_a_failure_of_its_source()
    {
        _orders.Shows(new Note("1", "open"));
        await StartAsync(_orders, _people);
        await _window.NextChangeAsync();
        await _window.NextChangeAsync();

        _orders.Fails(new SampleDatabaseException("unknown column", "42S22"));
        _people.Shows(new Note("ada", "writes"));
        await SecondAsync();

        Assert.Equal("people", (await _window.NextChangeAsync()).Name);
        for (var second = 0; second < 31; second++) await SecondAsync();
        var taken = await _window.NextChangeAsync();
        Assert.Equal(("orders", null), (taken.Name, taken.Removed));
        Assert.Equal(HostPhase.Ready, _state.Host.Phase);
        Assert.Single(_reports);
    }

    [Fact]
    public async Task Failure_that_comes_and_goes_is_reported_once()
    {
        // A source without a database has been read when the pump waits again
        var alarm = new ScriptedSource("alarm", needsDatabase: false);
        await StartAsync(alarm);
        for (var time = 0; time < 5; time++)
        {
            alarm.Fails(new InvalidOperationException());
            await SecondAsync();
            alarm.Shows(new Note("alarm", "calm"));
            await SecondAsync();
        }

        Assert.Single(_reports);
        await PassAsync(TimeSpan.FromMinutes(1));
        alarm.Fails(new InvalidOperationException());
        await SecondAsync();
        Assert.Equal(2, _reports.Count);
    }

    [Fact]
    public async Task New_epoch_does_not_name_the_age_of_the_last_one()
    {
        await StartAsync(new HostSection(_state), _people);
        await _window.NextChangeAsync();
        await _window.NextChangeAsync();
        _people.Fails(Gone);
        var lost = Assert.IsType<HostView>(Assert.Single((await ChangeWithinAsync(5)).Items));
        Assert.Contains("Du siehst den Stand", lost.Message);
        await _window.LeaveAsync();
        await PassAsync(TimeSpan.FromSeconds(299));
        _time.Advance(Second);
        await Wait.UntilAsync(() => _epochs == 2);

        Assert.True((await _window.NextAsync()).Fresh);
        var host = Assert.IsType<HostView>(Assert.Single((await _window.NextChangeAsync()).Items));

        Assert.Equal("Die Datenbank antwortet nicht. Laufende Arbeit geht weiter, Neues startet erst mit Verbindung.", host.Message);
    }

    [Fact]
    public async Task Size_of_what_was_read_counts()
    {
        _log = new LiveLog(byteCapacity: 100);
        await StartAsync(_people);
        await _window.NextChangeAsync();
        var (epoch, after) = (_window.Epoch, _window.Seq);
        await _window.LeaveAsync();
        _people.Shows(new Note("ada", new string('x', 200)));
        await SecondAsync();

        await using var back = _pump.Follow(epoch, after).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        Assert.True(await back.MoveNextAsync());
        Assert.True(back.Current.Fresh);
    }

    private void Start(params ILiveSource[] sources)
    {
        _pump = new LivePump(
            _log,
            _state,
            () =>
            {
                var epoch = Interlocked.Increment(ref _epochs);
                return _sourcesOfEpoch?.Invoke(epoch) ?? sources;
            },
            _time,
            _report ?? _reports.Enqueue);
        _window = new LiveWindow(_pump.Follow);
    }

    private async Task StartAsync(params ILiveSource[] sources)
    {
        Start(sources);
        Assert.True((await _window.NextAsync()).Fresh);
    }

    // The pump has read and waits for the clock. A query that still runs has a timer of its own, due later
    private Task SettledAsync() => Wait.UntilAsync(() => _time.PendingTimers == 1 && _time.NextDueIn <= Second);

    private Task SecondAsync() => PassAsync(Second);

    // One round, however long the time
    private async Task PassAsync(TimeSpan time)
    {
        await SettledAsync();
        _time.Advance(time);
        await SettledAsync();
    }

    // A query runs, its limit and the next round wait for the clock
    private Task AskingAsync() => Wait.UntilAsync(() => _time.PendingTimers == 2);

    private async Task LimitAsync()
    {
        await AskingAsync();
        var lost = Lost();
        _time.Advance(3 * Second);
        await Wait.UntilAsync(() => Lost() > lost);
    }

    private int Lost() => _phases.Count(phase => phase == HostPhase.NoDatabase);

    private async Task RoundAsync(ScriptedSource source)
    {
        var reads = source.Reads;
        await Wait.UntilAsync(() =>
        {
            if (source.Reads == reads) _time.Advance(Second);
            return source.Reads > reads;
        });
    }

    private async Task<LiveChange> ChangeWithinAsync(int seconds)
    {
        var next = _window.NextChangeAsync();
        for (var second = 0; second < seconds && !next.IsCompleted; second++) await SecondAsync();
        return await next;
    }
}
