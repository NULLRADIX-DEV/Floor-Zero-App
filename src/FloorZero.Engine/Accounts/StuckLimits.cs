namespace FloorZero.Engine.Accounts;

public sealed record StuckLimits(TimeSpan AcceptWait, TimeSpan InterruptWait)
{
    public static StuckLimits Default { get; } = new(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(5));

    // An empty task list without a further turn
    public TimeSpan QuietWait { get; init; } = TimeSpan.FromSeconds(30);

    // Background tasks that never end
    public TimeSpan TasksWait { get; init; } = TimeSpan.FromMinutes(10);
}
