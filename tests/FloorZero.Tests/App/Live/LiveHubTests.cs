using System.Net;
using System.Text.Json;
using FloorZero.Data;
using FloorZero.Host;
using FloorZero.Host.App.Contracts;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.App.Live;

public sealed class LiveHubTests : IAsyncDisposable
{
    private readonly AppFixture _app = new();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Hub_needs_the_secret()
    {
        await _app.StartAsync();
        var secret = await _app.EnterAsync();

        foreach (var (key, origin) in new[]
        {
            (null, _app.Url), ("", _app.Url), (secret + "0", _app.Url), (_app.NewTicket(), _app.Url), (secret, null), (secret, "http://example.org"),
        })
        {
            await using var refused = new HubSocket();
            Assert.False(await refused.OpenAsync(_app.Url, key, origin));
            Assert.Equal(HttpStatusCode.Unauthorized, refused.Status);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await _app.SendAsync("POST", "/live/negotiate?negotiateVersion=1")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _app.SendAsync("POST", $"/live/negotiate?access_token={secret}",
            change: request => request.Headers.Add("Origin", _app.Url))).Status);
        await using var allowed = new HubSocket();
        Assert.True(await allowed.OpenAsync(_app.Url, secret, _app.Url));
    }

    [Fact]
    public async Task Change_reaches_the_window()
    {
        await using var window = await OpenAsync();
        await window.FollowAsync(null, 0);

        var fresh = await window.NextBatchAsync();
        var starting = await window.NextBatchAsync();
        _app.State.Set(HostPhase.Ready, opened: new OpenedHost(SettingsSamples.Create(), new Database("Server=db.example.org")));
        var ready = await window.NextBatchAsync();

        Assert.Equal((true, 0, 0), (fresh.GetProperty("fresh").GetBoolean(), Seq(fresh), fresh.GetProperty("changes").GetArrayLength()));
        Assert.Equal((false, 1, "starting"), (starting.GetProperty("fresh").GetBoolean(), Seq(starting), Phase(starting)));
        Assert.Equal((false, 2, "ready"), (ready.GetProperty("fresh").GetBoolean(), Seq(ready), Phase(ready)));
        Assert.Equal(fresh.GetProperty("epoch").GetGuid(), ready.GetProperty("epoch").GetGuid());
        Assert.Equal(0, Assert.Single(ready.GetProperty("changes").EnumerateArray()).GetProperty("removed").GetArrayLength());
    }

    [Fact]
    public async Task New_connection_goes_on_with_the_number()
    {
        string epoch;
        await using (var first = await OpenAsync())
        {
            await first.FollowAsync(null, 0);
            epoch = (await first.NextBatchAsync()).GetProperty("epoch").GetString()!;
            Assert.Equal(1, Seq(await first.NextBatchAsync()));
        }

        await using var second = await OpenAsync();
        await second.FollowAsync(epoch, 1);
        var nothing = await second.NextBatchAsync();
        Assert.Equal((false, 1, 0), (nothing.GetProperty("fresh").GetBoolean(), Seq(nothing), nothing.GetProperty("changes").GetArrayLength()));
        _app.State.Set(HostPhase.NeedsSetup);

        var next = await second.NextBatchAsync();
        Assert.Equal((false, 2, "needsSetup"), (next.GetProperty("fresh").GetBoolean(), Seq(next), Phase(next)));
    }

    [Fact]
    public async Task Error_shows_no_details()
    {
        await using var window = await OpenAsync();

        await window.FollowAsync("acme", 0);

        var answer = await window.NextAsync(HubSocket.Completion);
        Assert.DoesNotContain("acme", $"{answer}");
        Assert.DoesNotContain("Exception", $"{answer}");
        Assert.DoesNotContain("Guid", $"{answer}");
    }

    [Fact]
    public async Task Successful_call_is_seen_at_once()
    {
        var orders = new ScriptedSource("orders", needsDatabase: false).Shows(new Note("1", "open"));
        await _app.StartAsync(sources: [orders]);
        await using var window = await OpenAsync();
        await window.FollowAsync(null, 0);
        await window.NextBatchAsync();
        await window.NextBatchAsync();
        await Wait.UntilAsync(() => _app.Time.PendingTimers == 1);

        orders.Shows(new Note("1", "decided"));
        await _app.CallAsync("sample.echo", """{ "text": "hello" }""");

        Assert.Equal("decided", $"{(await window.NextBatchAsync()).GetProperty("changes")[0].GetProperty("items")[0].GetProperty("text")}");
    }

    [Fact]
    public async Task Closed_window_leaves_and_the_pump_rests()
    {
        await _app.StartAsync(sources: [new ScriptedSource("orders", needsDatabase: false)]);
        await using (var window = await OpenAsync())
        {
            await window.FollowAsync(null, 0);
            await window.NextBatchAsync();
            await window.NextBatchAsync();
        }

        // A watched pump has a new timer long before the pause ends
        await Wait.UntilAsync(async () =>
        {
            _app.Time.Advance(TimeSpan.FromMinutes(5));
            await Task.Delay(100, TestContext.Current.CancellationToken);
            return _app.Time.PendingTimers == 0;
        }, TimeSpan.FromMilliseconds(50));
    }

    [Fact]
    public async Task Only_sockets_are_offered()
    {
        await _app.StartAsync();
        var bearer = $"Bearer {await _app.EnterAsync()}";

        var offer = await _app.SendAsync("POST", "/live/negotiate?negotiateVersion=1", bearer);
        var events = await _app.SendAsync("GET", "/live", bearer, change: request => request.Headers.Add("Accept", "text/event-stream"));

        var transports = JsonSerializer.Deserialize<JsonElement>(offer.Body).GetProperty("availableTransports").EnumerateArray();
        Assert.Equal("WebSockets", Assert.Single(transports).GetProperty("transport").GetString());
        Assert.InRange((int)events.Status, 400, 499);
    }

    [Fact]
    public async Task Open_window_does_not_hold_up_the_end()
    {
        await using var window = await OpenAsync();
        await window.FollowAsync(null, 0);
        await window.NextBatchAsync();

        await _app.StopAsync().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(await window.IsClosedAsync());
    }

    private async Task<HubSocket> OpenAsync()
    {
        if (!_app.IsStarted) await _app.StartAsync();
        var window = new HubSocket();
        Assert.True(await window.OpenAsync(_app.Url, await _app.EnterAsync(), _app.Url));
        return window;
    }

    private static int Seq(JsonElement batch) => batch.GetProperty("seq").GetInt32();

    private static string? Phase(JsonElement batch)
    {
        var change = Assert.Single(batch.GetProperty("changes").EnumerateArray());
        Assert.Equal("host", change.GetProperty("name").GetString());
        return Assert.Single(change.GetProperty("items").EnumerateArray()).GetProperty("phase").GetString();
    }
}
