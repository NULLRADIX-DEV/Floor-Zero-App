using FloorZero.Host.App;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.App;

public sealed class AppKeysTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly AppKeys _keys;

    public AppKeysTests() => _keys = new AppKeys(_time);

    [Fact]
    public void Ticket_and_secret_are_32_random_bytes()
    {
        var ticket = _keys.NewTicket();
        var secret = _keys.Enter(ticket);

        Assert.Matches("^[0-9a-f]{64}$", ticket);
        Assert.Matches("^[0-9a-f]{64}$", secret);
        Assert.NotEqual(ticket, secret);
        Assert.NotEqual(ticket, _keys.NewTicket());
    }

    [Fact]
    public void Secret_is_the_same_for_every_window_and_new_with_every_start()
    {
        var other = new AppKeys(_time);
        var secret = _keys.Enter(_keys.NewTicket())!;

        Assert.Equal(secret, _keys.Enter(_keys.NewTicket()));
        Assert.True(_keys.IsSecret(secret));
        Assert.False(other.IsSecret(secret));
    }

    [Fact]
    public void Ticket_works_once()
    {
        var first = _keys.NewTicket();
        var second = _keys.NewTicket();

        Assert.NotNull(_keys.Enter(first));
        Assert.Null(_keys.Enter(first));
        Assert.NotNull(_keys.Enter(second));
    }

    [Fact]
    public async Task Ticket_works_once_for_many_at_the_same_time()
    {
        var ticket = _keys.NewTicket();
        using var start = new Barrier(8);

        var secrets = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Factory.StartNew(() =>
        {
            start.SignalAndWait();
            return _keys.Enter(ticket);
        }, TaskCreationOptions.LongRunning)));

        Assert.Single(secrets, secret => secret is not null);
    }

    [Theory]
    [InlineData(59, true)]
    [InlineData(60, false)]
    public void Ticket_ends_after_a_minute(int seconds, bool works)
    {
        var ticket = _keys.NewTicket();

        _time.Advance(TimeSpan.FromSeconds(seconds));

        Assert.Equal(works, _keys.Enter(ticket) is not null);
    }

    [Fact]
    public void Clock_set_back_does_not_extend_a_ticket()
    {
        var ticket = _keys.NewTicket();

        _time.SetBack(TimeSpan.FromHours(1));
        _time.Advance(TimeSpan.FromMinutes(1));

        Assert.Null(_keys.Enter(ticket));
    }

    [Fact]
    public void Ticket_is_no_secret_and_secret_is_no_ticket()
    {
        var ticket = _keys.NewTicket();
        Assert.False(_keys.IsSecret(ticket));

        var secret = _keys.Enter(ticket)!;

        Assert.Null(_keys.Enter(secret));
        Assert.False(_keys.IsSecret(""));
        Assert.False(_keys.IsSecret(secret[..^1]));
        Assert.False(_keys.IsSecret(secret + "0"));
        Assert.False(_keys.IsSecret(secret.ToUpperInvariant()));
    }
}
