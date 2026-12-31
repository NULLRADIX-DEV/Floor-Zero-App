using System.Security.Cryptography;
using System.Text;
using FloorZero.Core.Guarding;

namespace FloorZero.Host.Guarding;

public sealed class GuardSessions
{
    private readonly Dictionary<Guid, (byte[] Token, GuardScope Scope)> _sessions = [];
    private readonly Dictionary<Guid, HashSet<string>> _asked = [];
    private readonly Lock _lock = new();

    public string Register(Guid sessionId, GuardScope scope)
    {
        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        lock (_lock)
        {
            _sessions[sessionId] = (Encoding.UTF8.GetBytes(token), scope);
        }

        return token;
    }

    public void Update(Guid sessionId, GuardScope scope)
    {
        lock (_lock)
        {
            _sessions[sessionId] = (_sessions[sessionId].Token, scope);
        }
    }

    public void Remove(Guid sessionId)
    {
        lock (_lock)
        {
            _sessions.Remove(sessionId);
            _asked.Remove(sessionId);
        }
    }

    // Every tool that runs has to be found here
    public bool WasAsked(Guid sessionId, string toolUseId)
    {
        lock (_lock)
        {
            return _asked.TryGetValue(sessionId, out var ids) && ids.Contains(toolUseId);
        }
    }

    internal void RememberAsked(Guid sessionId, string toolUseId)
    {
        lock (_lock)
        {
            if (!_sessions.ContainsKey(sessionId)) return;
            if (!_asked.TryGetValue(sessionId, out var ids)) _asked[sessionId] = ids = [];
            ids.Add(toolUseId);
        }
    }

    internal (Guid Id, GuardScope Scope)? Find(string token)
    {
        var given = Encoding.UTF8.GetBytes(token);
        (Guid, GuardScope)? found = null;
        lock (_lock)
        {
            // No early exit, the time must not tell which session matched
            foreach (var (id, session) in _sessions)
            {
                if (CryptographicOperations.FixedTimeEquals(given, session.Token)) found = (id, session.Scope);
            }
        }

        return found;
    }
}
