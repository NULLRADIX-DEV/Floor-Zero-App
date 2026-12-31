namespace FloorZero.Data;

internal sealed class LossReport(ProblemSink sink, TimeProvider time)
{
    private static readonly TimeSpan DropReportGap = TimeSpan.FromMinutes(1);

    private readonly Lock _gate = new();
    private int _unreportedDrops;
    private long? _lastDropReport;
    private int _postedAfterClose;

    public void Count(int dropped)
    {
        lock (_gate)
        {
            _unreportedDrops += dropped;
        }
    }

    public void ReportDue() => Report(evenIfRecent: false);

    public void ReportRest() => Report(evenIfRecent: true);

    public void Lost(int count)
    {
        if (count > 0) sink.Report($"Ereignisse verloren: {count}. Sie ließen sich weder senden noch speichern und fehlen in der Anzeige.");
    }

    public void PostedAfterClose()
    {
        if (Interlocked.Exchange(ref _postedAfterClose, 1) == 0)
        {
            sink.Report("Floor Zero wird gerade beendet. Ereignisse, die jetzt noch kommen, werden nicht gespeichert.");
        }
    }

    private void Report(bool evenIfRecent)
    {
        int total;
        lock (_gate)
        {
            if (_unreportedDrops == 0) return;
            if (!evenIfRecent && _lastDropReport is { } last && time.GetElapsedTime(last) < DropReportGap) return;
            _lastDropReport = time.GetTimestamp();
            total = _unreportedDrops;
            _unreportedDrops = 0;
        }

        sink.Report($"Ereignisse verworfen: {total}. Weder Festplatte noch Datenbank nimmt sie an, sie fehlen in der Anzeige.");
    }
}
