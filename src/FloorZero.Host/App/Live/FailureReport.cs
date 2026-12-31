namespace FloorZero.Host.App.Live;

// Tells a failure once, and again only after a good while without one
internal sealed class FailureReport(string what, TimeProvider time, Action<string> report)
{
    private static readonly TimeSpan Calm = TimeSpan.FromMinutes(1);

    private bool _told;
    private long? _goodSince;

    public void Good() => _goodSince ??= time.GetTimestamp();

    public void Failed(Exception exception)
    {
        if (!_told || (_goodSince is { } since && time.GetElapsedTime(since) >= Calm))
        {
            // Another message can hold a secret
            var message = exception is HostException ? $" {exception.Message}" : "";
            report($"{what} failed: {exception.GetType()}{message}{Environment.NewLine}{exception.StackTrace}");
        }

        (_told, _goodSince) = (true, null);
    }
}
