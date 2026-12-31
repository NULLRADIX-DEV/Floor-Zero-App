namespace FloorZero.Data;

internal sealed class FileProblems(ProblemSink sink, TimeProvider time)
{
    // Other hosts read and delete the same files, so short failures are normal
    private static readonly TimeSpan FailingPatience = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan LockedPatience = TimeSpan.FromHours(1);

    private enum Trouble { Failing, Locked, BadLines }

    private readonly HashSet<(string Path, Trouble)> _reported = [];
    private readonly Dictionary<(string Path, Trouble), long> _since = [];

    public void Prune(IReadOnlyCollection<string> present)
    {
        _reported.RemoveWhere(key => !present.Contains(key.Path));
        foreach (var gone in _since.Keys.Where(key => !present.Contains(key.Path)).ToList())
        {
            _since.Remove(gone);
        }
    }

    public void Failing(string path) => Lasting(path, Trouble.Failing, FailingPatience,
        $"Auf \"{Path.GetFileName(path)}\" im Zwischenspeicher kann nicht zugegriffen werden. Floor Zero versucht es weiter.");

    public void Locked(string path) => Lasting(path, Trouble.Locked, LockedPatience,
        $"Die Datei \"{Path.GetFileName(path)}\" ist seit über einer Stunde durch ein anderes Programm gesperrt. Ihre Ereignisse werden gesendet, sobald sie frei ist.");

    public void Opened(string path)
    {
        _since.Remove((path, Trouble.Failing));
        _since.Remove((path, Trouble.Locked));
    }

    public void BadLines(string path) =>
        Once(path, Trouble.BadLines, $"In der Datei \"{Path.GetFileName(path)}\" sind Zeilen unlesbar. Sie werden übersprungen, der Rest wird gesendet.");

    private void Lasting(string path, Trouble trouble, TimeSpan patience, string text)
    {
        if (_since.TryAdd((path, trouble), time.GetTimestamp()) || time.GetElapsedTime(_since[(path, trouble)]) < patience) return;
        if (Path.Exists(path)) Once(path, trouble, text);
    }

    private void Once(string path, Trouble trouble, string text)
    {
        if (_reported.Add((path, trouble))) sink.Report(text);
    }
}
