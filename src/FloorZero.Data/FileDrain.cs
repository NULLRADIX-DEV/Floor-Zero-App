namespace FloorZero.Data;

internal sealed class FileDrain(OutboxJournal journal, EventSender sender, FileProblems problems, TimeProvider time)
{
    private readonly HashSet<string> _done = [];
    private readonly RetrySchedule<string> _retries = new(time);

    public async Task RunAsync(CancellationToken ct)
    {
        if (ListFiles() is not { } paths) return;

        problems.Prune(paths);
        _retries.Prune(paths);
        _done.IntersectWith(paths);
        foreach (var path in paths)
        {
            await DrainAsync(path, ct);
        }
    }

    private IReadOnlyList<string>? ListFiles()
    {
        try
        {
            return journal.Pending();
        }
        catch (Exception exception) when (DiskFault.Is(exception))
        {
            problems.Failing(journal.Folder);
            return null;
        }
    }

    private async Task DrainAsync(string path, CancellationToken ct)
    {
        if (_done.Contains(path))
        {
            Delete(path);
            return;
        }

        if (!_retries.IsDue(path)) return;

        JournalRead read;
        try
        {
            read = journal.Read(path);
        }
        catch (Exception exception) when (DiskFault.Is(exception))
        {
            problems.Failing(path);
            return;
        }

        if (read.State == JournalFileState.Locked)
        {
            problems.Locked(path);
            return;
        }

        problems.Opened(path);
        if (read.State != JournalFileState.Ready) return;

        if (read.BadLines > 0) problems.BadLines(path);
        if ((await sender.SendAsync(read.Events, ct)).Count > 0)
        {
            _retries.Delay(path);
            return;
        }

        _done.Add(path);
        Delete(path);
    }

    private void Delete(string path)
    {
        try
        {
            journal.Delete(path);
        }
        catch (Exception exception) when (DiskFault.Is(exception))
        {
            problems.Failing(path);
        }
    }
}
