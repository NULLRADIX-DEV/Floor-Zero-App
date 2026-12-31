using FloorZero.Core.Events;
using FloorZero.Core.Sessions;
using FloorZero.Data;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class SessionStoreTests : IAsyncLifetime
{
    private readonly DatabaseFixture _fixture = new();
    private readonly Guid _device = Guid.NewGuid();
    private Database _database = null!;
    private Guid _company;
    private SessionStore _sessions = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => _fixture.InitializeAsync();

    public ValueTask DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task New_session_is_running_with_its_order()
    {
        await StartAsync();
        var id = await CreateAsync("Auftrag");

        var session = Assert.Single(await _sessions.ListOpenAsync(Token));
        Assert.Equal(id, session.Id);
        Assert.Equal(SessionState.Running, session.State);
        Assert.Null(session.HoldReason);
        Assert.Null(session.ClaudeSessionId);
        Assert.Equal("/work", session.WorkFolder);
        Assert.Equal(["Auftrag"], session.Pending);
    }

    [Fact]
    public async Task Company_without_a_row_is_not_made_here()
    {
        await StartAsync();
        var other = new SessionStore(_database, Guid.NewGuid(), _device);

        Assert.False(await other.CreateAsync(Guid.NewGuid(), "desk", "haiku", null, [], Token));
    }

    [Fact]
    public async Task Claude_session_folder_and_model_are_kept()
    {
        await StartAsync();
        var id = await CreateAsync("Auftrag");

        await _sessions.SetClaudeSessionAsync(id, "claude-1", Token);
        await _sessions.SetWorkFolderAsync(id, "/other", Token);

        var session = Assert.Single(await _sessions.ListOpenAsync(Token));
        Assert.Equal(("claude-1", "/other", "haiku", 0.5m), (session.ClaudeSessionId, session.WorkFolder, session.Model, session.MaxBudgetUsd));
        Assert.Equal(session, await _sessions.FindAsync(id, Token) is { } found ? found with { Pending = session.Pending } : null);
    }

    [Fact]
    public async Task Session_that_never_started_is_deleted()
    {
        await StartAsync();
        var id = await CreateAsync();

        await _sessions.DeleteAsync(id, Token);

        Assert.Null(await _sessions.FindAsync(id, Token));
    }

    [Fact]
    public async Task End_stores_state_reason_and_messages_without_secrets()
    {
        await StartAsync();
        var id = await CreateAsync("Auftrag");
        var secret = TestSecret.GitHubToken();

        await _sessions.EndAsync(id, SessionState.Parked, "Grund", ["eins", $"Key {secret}"], Token);

        var session = Assert.Single(await _sessions.ListOpenAsync(Token));
        Assert.Equal((SessionState.Parked, "Grund"), (session.State, session.HoldReason));
        Assert.Equal("eins", session.Pending[0]);
        Assert.DoesNotContain(secret, session.Pending[1]);
    }

    [Fact]
    public async Task End_without_messages_keeps_the_stored_ones()
    {
        await StartAsync();
        var id = await CreateAsync("Auftrag");

        await _sessions.EndAsync(id, SessionState.Parked, null, null, Token);

        Assert.Equal(["Auftrag"], Assert.Single(await _sessions.ListOpenAsync(Token)).Pending);
    }

    [Fact]
    public async Task Ended_sessions_are_not_open_and_running_ones_come_first()
    {
        await StartAsync();
        var parked = await CreateAsync();
        await _sessions.EndAsync(parked, SessionState.Parked, null, null, Token);
        var ended = await CreateAsync();
        await _sessions.EndAsync(ended, SessionState.Ended, null, null, Token);
        var running = await CreateAsync();

        Assert.Equal([running, parked], (await _sessions.ListOpenAsync(Token)).Select(session => session.Id));
    }

    [Fact]
    public async Task Session_of_another_device_is_neither_listed_nor_changed()
    {
        await StartAsync();
        var id = await CreateAsync("Auftrag");
        var other = new SessionStore(_database, _company, Guid.NewGuid());
        var seen = Assert.Single(await _sessions.ListOpenAsync(Token));

        Assert.Empty(await other.ListOpenAsync(Token));
        Assert.False(await other.TryClaimAsync(seen, Token));
        await other.EndAsync(id, SessionState.Ended, null, [], Token);
        await other.SetWorkFolderAsync(id, "/elsewhere", Token);
        await other.DeleteAsync(id, Token);
        await other.SetClaudeSessionAsync(id, "claude-9", Token);

        var session = Assert.Single(await _sessions.ListOpenAsync(Token));
        Assert.Equal(seen with { Pending = [] }, session with { Pending = [] });
        Assert.Equal(["Auftrag"], session.Pending);
    }

    [Fact]
    public async Task Session_is_claimed_once()
    {
        await StartAsync();
        await CreateAsync();
        var seen = Assert.Single(await _sessions.ListOpenAsync(Token));

        var claims = await Task.WhenAll(_sessions.TryClaimAsync(seen, Token), _sessions.TryClaimAsync(seen, Token));

        Assert.Single(claims, claimed => claimed);
    }

    [Fact]
    public async Task Costs_of_a_session_add_up_and_count_once()
    {
        await StartAsync();
        var id = await CreateAsync();
        var usage = new UsageStore(_database, _company);
        var events = new EventStore(_database);
        var first = Cost(id, "0.25");

        Assert.Equal(0, await usage.TotalAsync(id, Token));
        await events.AppendAsync([first, Cost(id, "0.000001"), Cost(await CreateAsync(), "1")], Token);
        await events.AppendAsync([first], Token);

        Assert.Equal(0.250001m, await usage.TotalAsync(id, Token));
    }

    [Fact]
    public async Task Cost_of_an_unknown_session_does_not_block_the_log()
    {
        await StartAsync();

        await new EventStore(_database).AppendAsync([Cost(Guid.NewGuid(), "1")], Token);
    }

    private FloorEvent Cost(Guid session, string amount) =>
        EventSamples.Create(_company) with { SessionId = session, Kind = FloorEvent.CostKind, Summary = amount };

    private async Task StartAsync()
    {
        _database = await _fixture.OpenAsync(Token);
        _company = await CompanySeed.AddCompanyAsync(_database, Token);
        _sessions = new SessionStore(_database, _company, _device);
    }

    private async Task<Guid> CreateAsync(params string[] pending)
    {
        var id = Guid.NewGuid();
        Assert.True(await _sessions.CreateAsync(id, "desk", "haiku", 0.5m, pending, Token));
        await _sessions.SetWorkFolderAsync(id, "/work", Token);
        return id;
    }
}
