namespace FloorZero.Engine.Accounts;

internal sealed class CrashBudget(TimeProvider time)
{
    private const int MaxResumes = 2;

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    private readonly Queue<DateTimeOffset> _resumes = new();

    public bool TryUse()
    {
        var now = time.GetUtcNow();
        while (_resumes.TryPeek(out var at) && now - at >= Window)
        {
            _resumes.Dequeue();
        }

        if (_resumes.Count >= MaxResumes)
        {
            return false;
        }

        _resumes.Enqueue(now);
        return true;
    }
}
