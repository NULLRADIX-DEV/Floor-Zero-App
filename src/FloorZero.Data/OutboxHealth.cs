namespace FloorZero.Data;

internal sealed class OutboxHealth(ProblemSink sink)
{
    private volatile bool _diskOk = true;
    private volatile bool _writerOk = true;

    public bool Online => _diskOk && _writerOk;

    public bool WriterOk => _writerOk;

    public void DiskWorks() => _diskOk = true;

    public void WriterWorks() => _writerOk = true;

    // Callers serialize the disk state, the report may run outside their lock
    public bool DiskBroke()
    {
        var first = _diskOk;
        _diskOk = false;
        return first;
    }

    public void ReportDiskFailure() =>
        sink.Report("Die Festplatte nimmt keine Ereignisse an. Sie warten im Arbeitsspeicher, bis die Datenbank sie annimmt.");

    public void WriterFailed()
    {
        if (!_writerOk) return;
        _writerOk = false;
        sink.Report("Die Datenbank ist nicht erreichbar. Die Ereignisse werden aufbewahrt und später nachgesendet.");
    }
}
