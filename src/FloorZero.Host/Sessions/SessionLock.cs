using FloorZero.Core;

namespace FloorZero.Host.Sessions;

// Held while a process works on the session, a killed process lets it go
public sealed class SessionLock : IDisposable
{
    // Another process may look whether it is held, which takes it for a moment
    private const int Attempts = 10;

    private readonly FileStream _file;
    private bool _discard;

    private SessionLock(FileStream file) => _file = file;

    public static SessionLock? TryTake(Guid sessionId)
    {
        Directory.CreateDirectory(FloorZeroPaths.Sessions);
        var path = Path.Combine(FloorZeroPaths.Sessions, $"{sessionId:N}.lock");
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return new SessionLock(new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None));
            }
            catch (IOException)
            {
                if (attempt == Attempts)
                {
                    return null;
                }

                Thread.Sleep(20);
            }
        }
    }

    public static bool IsHeld(Guid sessionId)
    {
        using var free = TryTake(sessionId);
        return free is null;
    }

    // For a session that is over for good
    public void Discard() => _discard = true;

    public void Dispose()
    {
        _file.Dispose();
        if (_discard)
        {
            try
            {
                File.Delete(_file.Name);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
