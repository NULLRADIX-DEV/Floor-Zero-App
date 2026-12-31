namespace FloorZero.Host.Sessions;

// Keeps the database writes of a session in order and off the event loop
public sealed class SessionWrites(Action<string> report)
{
    private readonly Lock _lock = new();
    private readonly List<Func<CancellationToken, Task>> _failed = [];
    private Task _last = Task.CompletedTask;

    public void Add(Func<CancellationToken, Task> write)
    {
        lock (_lock)
        {
            _last = RunAsync(_last, write);
        }
    }

    // Failed writes get one more try
    public async Task FlushAsync(CancellationToken ct)
    {
        Task last;
        lock (_lock)
        {
            last = _last;
        }

        await last.WaitAsync(ct);
        List<Func<CancellationToken, Task>> again;
        lock (_lock)
        {
            again = [.. _failed];
            _failed.Clear();
        }

        var lost = 0;
        foreach (var write in again)
        {
            try
            {
                await write(ct);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                lost++;
            }
        }

        if (lost > 0)
        {
            report($"{lost} Angaben zur Sitzung ließen sich nicht in der Datenbank speichern.");
        }
    }

    private async Task RunAsync(Task before, Func<CancellationToken, Task> write)
    {
        await before;
        try
        {
            await Task.Run(() => write(CancellationToken.None));
        }
        catch (Exception)
        {
            lock (_lock)
            {
                _failed.Add(write);
            }
        }
    }
}
