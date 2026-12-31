namespace FloorZero.Engine.Claude;

internal sealed record DrainLimits(TimeSpan Idle, TimeSpan Total)
{
    public static DrainLimits Default { get; } = new(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30));
}
