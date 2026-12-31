namespace FloorZero.Host.App.Live;

// Decides when the sources are read: every second and after a wake, never without a window for long
public sealed class LivePump : IAsyncDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(5);

    private readonly LiveLog _log;
    private readonly AppState _state;
    private readonly Func<IReadOnlyList<ILiveSource>> _newSources;
    private readonly TimeProvider _time;
    private readonly Action<string> _report;
    private readonly FailureReport _failures;
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _running;
    private volatile TaskCompletionSource _woken = NewSignal();

    // Sources remember what they gave out, so every epoch gets new ones
    public LivePump(LiveLog log, AppState state, Func<IReadOnlyList<ILiveSource>> newSources, TimeProvider time, Action<string> report)
    {
        (_log, _state, _newSources, _time) = (log, state, newSources, time);
        _report = text => TryReport(report, text);
        _failures = new FailureReport("Live pump", time, _report);
        _state.Changed += Wake;
        _running = RunAsync(NewRound(), _stop.Token);
    }

    public LiveReader Follow(Guid? epoch, long after)
    {
        var reader = _log.Follow(epoch, after);
        Wake();
        return reader;
    }

    public void Wake() => _woken.TrySetResult();

    public async ValueTask DisposeAsync()
    {
        _state.Changed -= Wake;
        await _stop.CancelAsync();
        await _running.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private LiveRound NewRound() => new(_log, _state, _newSources(), _time, _report);

    // Without a console there is nobody to tell, the pump goes on
    private static void TryReport(Action<string> report, string text)
    {
        try
        {
            report(text);
        }
        catch (Exception)
        {
        }
    }

    // Whatever fails, the next second tries again, windows must never be left with an old state
    private async Task RunAsync(LiveRound? round, CancellationToken ct)
    {
        while (true)
        {
            try
            {
                round ??= NewRound();
                await RestAsync(ct);
                await ReadWhileWatchedAsync(round, ct);
                round = null;
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                _failures.Failed(exception);
                await Task.Delay(Interval, _time, ct);
            }
        }
    }

    private async Task RestAsync(CancellationToken ct)
    {
        while (true)
        {
            _woken = NewSignal();
            if (_log.HasReaders) return;
            await WaitAsync(Timeout.InfiniteTimeSpan, ct);
        }
    }

    private async Task ReadWhileWatchedAsync(LiveRound round, CancellationToken ct)
    {
        var watched = _time.GetTimestamp();
        var database = Task.CompletedTask;
        try
        {
            while (true)
            {
                _woken = NewSignal();
                var goesOn = await round.ReadOwnAsync(ct);

                // A database still busy with the last round is asked again as soon as it is done
                var isBusy = !database.IsCompleted;
                if (!isBusy)
                {
                    // Throws what went wrong in the last one
                    await database;
                    if (goesOn) database = round.ReadDatabaseAsync(ct);
                }

                _failures.Good();
                await WaitAsync(Interval, ct, isBusy ? database : null);

                if (_log.HasReaders) watched = _time.GetTimestamp();
                else if (_time.GetElapsedTime(watched) >= Patience && database.IsCompleted && _log.StartOver()) return;
            }
        }
        finally
        {
            await database.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private async Task WaitAsync(TimeSpan longest, CancellationToken ct, Task? orUntil = null)
    {
        using var pause = CancellationTokenSource.CreateLinkedTokenSource(ct);
        await Task.WhenAny(_woken.Task, orUntil ?? _woken.Task, Task.Delay(longest, _time, pause.Token));
        await pause.CancelAsync();
        ct.ThrowIfCancellationRequested();
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
