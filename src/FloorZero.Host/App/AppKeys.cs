using System.Security.Cryptography;
using System.Text;

namespace FloorZero.Host.App;

public sealed class AppKeys(TimeProvider time)
{
    private static readonly TimeSpan TicketLife = TimeSpan.FromMinutes(1);

    private readonly string _secret = NewKey();
    private readonly List<(string Key, long Made)> _tickets = [];
    private readonly Lock _lock = new();

    public string NewTicket()
    {
        var ticket = NewKey();
        lock (_lock)
        {
            DropOldTickets();
            _tickets.Add((ticket, time.GetTimestamp()));
        }

        return ticket;
    }

    // The secret for a ticket nobody used yet, otherwise null
    public string? Enter(string ticket)
    {
        lock (_lock)
        {
            DropOldTickets();
            return _tickets.RemoveAll(known => IsSame(ticket, known.Key)) > 0 ? _secret : null;
        }
    }

    public bool IsSecret(string given) => IsSame(given, _secret);

    private void DropOldTickets() => _tickets.RemoveAll(ticket => time.GetElapsedTime(ticket.Made) >= TicketLife);

    private static string NewKey() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    private static bool IsSame(string given, string key) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(key));
}
