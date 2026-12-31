using FloorZero.Core.Events;
using FloorZero.Core.Text;

namespace FloorZero.Data;

public sealed class EventOutbox : IAsyncDisposable
{
    private static readonly TimeSpan DisposeBudget = TimeSpan.FromSeconds(5);

    private const int MemoryLimit = 10_000;

    private readonly OutboxJournal _journal;
    private readonly EventBuffer _memory = new(MemoryLimit);
    private readonly OutboxHealth _health;
    private readonly LossReport _losses;
    private readonly FileDrain _files;
    private readonly MemoryDrain _buffered;
    private readonly TimeProvider _time;
    private readonly SemaphoreSlim _flushing = new(1, 1);
    private readonly CancellationTokenSource _stop = new();
    private readonly CancellationToken _stopping;
    private readonly Lock _posting = new();
    private readonly Task _loop;
    private bool _closed;
    private int _disposed;

    public EventOutbox(IEventWriter writer, string folder, TimeProvider time)
        : this(writer, new OutboxJournal(folder, time), time)
    {
    }

    internal EventOutbox(IEventWriter writer, OutboxJournal journal, TimeProvider time)
    {
        _time = time;
        _journal = journal;
        var sink = new ProblemSink(text => Problem?.Invoke(text));
        _health = new OutboxHealth(sink);
        _losses = new LossReport(sink, time);
        var sender = new EventSender(writer, new RejectedEvents(journal, sink).TryMove);
        _files = new FileDrain(journal, sender, new FileProblems(sink, time), time);
        _buffered = new MemoryDrain(_memory, sender, _losses, time);
        _stopping = _stop.Token;
        _loop = Task.Run(() => RunAsync(_stopping));
    }

    public event Action<string>? Problem;

    public bool Online => _health.Online;

    public void Post(FloorEvent floorEvent)
    {
        var clean = floorEvent with
        {
            Summary = EventText.Clean(floorEvent.Summary),
            Detail = floorEvent.Detail is null ? null : EventText.Clean(floorEvent.Detail),
        };
        bool closed;
        var diskBroke = false;
        // No report inside the lock: a handler may wait for another poster
        lock (_posting)
        {
            closed = _closed;
            if (!closed) diskBroke = Store(clean);
        }

        if (closed)
        {
            _losses.PostedAfterClose();
            return;
        }

        _losses.ReportDue();
        if (diskBroke) _health.ReportDiskFailure();
    }

    public async Task FlushAsync(CancellationToken ct)
    {
        // Dispose ends a running flush, so its events are back before memory is saved
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _stopping);
        await SendPendingAsync(linked.Token);
    }

    private async Task SendPendingAsync(CancellationToken ct)
    {
        await _flushing.WaitAsync(ct);
        try
        {
            _journal.Seal();
            await _files.RunAsync(ct);
            await _buffered.RunAsync(ct);
            _health.WriterWorks();
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _health.WriterFailed();
        }
        finally
        {
            _losses.ReportDue();
            _flushing.Release();
            // A flush that outlived dispose has put events back after they were saved
            if (IsClosed()) SaveAndClose(ct);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
        using var deadline = new CancellationTokenSource(DisposeBudget, _time);
        try
        {
            await _stop.CancelAsync();
            try
            {
                await _loop.WaitAsync(deadline.Token);
                await SendPendingAsync(deadline.Token);
            }
            catch (Exception)
            {
                // Whatever is still unsent goes to disk below
            }
        }
        finally
        {
            Close();
            SaveAndClose(deadline.Token);
            _stop.Dispose();
        }
    }

    // True when the disk has just stopped working
    private bool Store(FloorEvent floorEvent)
    {
        try
        {
            _journal.Append(floorEvent);
            _health.DiskWorks();
            return false;
        }
        catch (Exception exception) when (DiskFault.Is(exception))
        {
            _losses.Count(_memory.Add(floorEvent));
            return _health.DiskBroke();
        }
    }

    private void Close()
    {
        lock (_posting)
        {
            _closed = true;
        }
    }

    private bool IsClosed()
    {
        lock (_posting)
        {
            return _closed;
        }
    }

    private void SaveAndClose(CancellationToken deadline)
    {
        SaveMemory(deadline);
        _losses.ReportRest();
        _journal.Dispose();
    }

    private async Task RunAsync(CancellationToken ct)
    {
        var delay = Backoff.First;
        try
        {
            while (true)
            {
                await Task.Delay(delay, _time, ct);
                await SendPendingAsync(ct);
                delay = _health.WriterOk ? Backoff.First : Backoff.Next(delay);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
    }

    private void SaveMemory(CancellationToken deadline)
    {
        var events = _memory.Take();
        var lost = 0;
        for (var i = 0; i < events.Count; i++)
        {
            try
            {
                _journal.Append(events[i]);
            }
            catch (Exception exception) when (DiskFault.Is(exception))
            {
                lost++;
                if (!deadline.IsCancellationRequested) continue;

                // A disk that fails slowly must not stretch dispose
                lost += events.Count - i - 1;
                break;
            }
        }

        _losses.Lost(lost);
    }
}
