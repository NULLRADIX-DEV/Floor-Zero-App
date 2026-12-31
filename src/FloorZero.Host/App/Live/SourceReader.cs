using System.Data.Common;
using FloorZero.Data;
using FloorZero.Host.App.Contracts;

namespace FloorZero.Host.App.Live;

// One source for one epoch: reads it and puts what changed on the log
internal sealed class SourceReader(ILiveSource source, LiveLog log, TimeProvider time, Action<string> report)
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan TrustedFor = TimeSpan.FromSeconds(30);

    private readonly FailureReport _failures = new($"Live source {source.Name}", time, report);
    private SectionDiff _sent = new();
    private bool _told;
    private bool _stopped;
    private long? _failingSince;
    private Task<IReadOnlyList<ILiveItem>>? _late;

    public bool NeedsDatabase => source.NeedsDatabase;

    // A lost database is thrown. A late source of the database has not failed yet, the round decides
    public async Task<SourceAnswer> ReadAsync(CancellationToken ct)
    {
        try
        {
            await AskAsync(ct);
            _failingSince = null;
            _failures.Good();
            return SourceAnswer.Read;
        }
        catch (TimeoutException) when (NeedsDatabase)
        {
            return SourceAnswer.Late;
        }
        catch (Exception exception) when (!IsLostDatabase(exception) && !ct.IsCancellationRequested)
        {
            Fail(exception);
            return SourceAnswer.Failed;
        }
    }

    private static bool IsLostDatabase(Exception exception) => exception is DbException database && !EventStore.IsStatementError(database);

    private async Task AskAsync(CancellationToken ct)
    {
        if (_late is { IsCompleted: false }) throw new TimeoutException();

        // A flow gives every entry out only once
        var late = _late;
        _late = null;
        if (late is { IsCompletedSuccessfully: true }) Publish(await late);

        Publish(await AnswerInTimeAsync(ct));
    }

    private async Task<IReadOnlyList<ILiveItem>> AnswerInTimeAsync(CancellationToken ct)
    {
        var end = new CancellationTokenSource();
        // On the pool, a source that blocks before its first await must not stop the pump
        var answer = Task.Run(() => source.ReadAsync(end.Token), CancellationToken.None);
        try
        {
            return await answer.WaitAsync(Limit, time, ct);
        }
        catch
        {
            _late = answer;

            // Not awaited, the driver asks the silent server to stop the query
            _ = end.CancelAsync();
            throw;
        }
    }

    private void Publish(IReadOnlyList<ILiveItem> items)
    {
        var (changed, gone) = _sent.Take(items);
        if (!source.Keeps) gone = [];

        // Told once even when empty, a window cannot tell empty from unread or still from quiet by itself
        var isFirst = !_told && (source.Keeps || _stopped);
        (_told, _stopped) = (true, false);
        if (isFirst || changed.Count + gone.Count > 0) log.Publish(new LiveChange(source.Name, changed, gone), source.Keeps, _sent.ChangedBytes);
    }

    public void Fail(Exception exception)
    {
        _failures.Failed(exception);
        _failingSince ??= time.GetTimestamp();
        if (_told && time.GetElapsedTime(_failingSince.Value) >= TrustedFor) TakeBack();
    }

    private void TakeBack()
    {
        // A flow goes on where it stopped, a section comes again as a whole
        if (source.Keeps) _sent = new SectionDiff();
        (_told, _stopped) = (false, true);
        log.Publish(new LiveChange(source.Name, [], Removed: null), source.Keeps);
    }
}
