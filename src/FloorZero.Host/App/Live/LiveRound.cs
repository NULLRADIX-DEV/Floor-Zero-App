using System.Data.Common;
using FloorZero.Host.App.Contracts;

namespace FloorZero.Host.App.Live;

// The sources of one epoch in two halves, so that a silent database holds up only its own
internal sealed class LiveRound
{
    private readonly AppState _state;
    private readonly TimeProvider _time;
    private readonly IReadOnlyList<SourceReader> _own;
    private readonly IReadOnlyList<SourceReader> _database;
    private volatile GoodRound? _lastGood;

    public LiveRound(LiveLog log, AppState state, IReadOnlyList<ILiveSource> sources, TimeProvider time, Action<string> report)
    {
        (_state, _time) = (state, time);
        var readers = sources.ToLookup(source => source.NeedsDatabase, source => new SourceReader(source, log, time, report));
        (_own, _database) = ([.. readers[false]], [.. readers[true]]);

        // The text of the last epoch names an age this one has not read
        if (state.Host.Phase == HostPhase.NoDatabase) TellLost();
    }

    // False when one of them lost the database, the round ends there
    public async Task<bool> ReadOwnAsync(CancellationToken ct)
    {
        try
        {
            await Task.WhenAll(_own.Select(reader => reader.ReadAsync(ct)));
            return true;
        }
        catch (DbException) when (!ct.IsCancellationRequested)
        {
            TellLost();
            return false;
        }
    }

    // All at once, so the slowest and not the sum decides how old the state gets
    public async Task ReadDatabaseAsync(CancellationToken ct)
    {
        if (!_state.IsOpened) return;
        var start = _time.GetLocalNow();
        SourceAnswer[] answers;
        try
        {
            answers = await Task.WhenAll(_database.Select(reader => reader.ReadAsync(ct)));
        }
        catch (DbException) when (!ct.IsCancellationRequested)
        {
            TellLost();
            return;
        }

        // One late among others that answered is a slow query, not a lost database
        if (answers.Contains(SourceAnswer.Read))
        {
            foreach (var (reader, answer) in _database.Zip(answers)) if (answer == SourceAnswer.Late) reader.Fail(new TimeoutException());
            _lastGood = new GoodRound(start);
            _state.Set(HostPhase.Ready, onlyFrom: [HostPhase.NoDatabase]);
        }
        else if (answers.Contains(SourceAnswer.Late))
        {
            TellLost();
        }
    }

    private void TellLost() => _state.Set(
        HostPhase.NoDatabase, LostDatabase.Tell(_lastGood?.Start, _time.GetLocalNow()), onlyFrom: [HostPhase.Ready, HostPhase.NoDatabase]);

    private sealed record GoodRound(DateTimeOffset Start);
}
