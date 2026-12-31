namespace FloorZero.Data;

internal static class Backoff
{
    private static readonly TimeSpan Max = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan First = TimeSpan.FromMilliseconds(250);

    public static TimeSpan Next(TimeSpan delay) => TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, Max.Ticks));
}
