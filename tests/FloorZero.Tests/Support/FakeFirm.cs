using FloorZero.Core.Firm;

namespace FloorZero.Tests.Support;

public sealed partial class FakeFirm : IFirmStores
{
    private readonly Lock _gate = new();
    private readonly FirmMemory _memory = new();
    private readonly TimeProvider _clock;

    public FakeFirm(TimeProvider clock)
    {
        _clock = clock;
        var projects = new FakeProjects(this);
        Projects = projects;
        Orders = new FakeOrders(this, projects);
        Topics = new FakeTopics(this);
        Messages = new FakeMessages(this);
        Questions = new FakeQuestions(this);
        Plans = new FakePlans(this);
        var alarm = new FakeAlarm(this);
        Alarm = alarm;
        State = new FakeFirmState(this, alarm);
    }

    // As a database that cannot be reached
    public bool Offline { get; set; }

    public IOrders Orders { get; }
    public ITopics Topics { get; }
    public IMessages Messages { get; }
    public IQuestions Questions { get; }
    public IPlans Plans { get; }
    public IProjects Projects { get; }
    public IAlarm Alarm { get; }
    public IFirmState State { get; }

    // One call is one transaction with one time
    internal async Task<T> CallAsync<T>(Func<FirmMemory, DateTimeOffset, T> call, CancellationToken ct)
    {
        // Callers meet each other, as with a real database
        await Task.Yield();
        ct.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (Offline) throw new FakeDbException("The database is gone.");
            return call(_memory, FirmMemory.AsStored(_clock.GetUtcNow()));
        }
    }

    internal Task CallAsync(Action<FirmMemory, DateTimeOffset> call, CancellationToken ct) =>
        CallAsync((memory, now) =>
        {
            call(memory, now);
            return true;
        }, ct);
}
