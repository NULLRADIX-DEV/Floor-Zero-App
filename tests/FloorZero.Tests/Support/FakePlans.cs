using FloorZero.Core.Firm;
using FloorZero.Core.Text;

namespace FloorZero.Tests.Support;

internal sealed class FakePlans(FakeFirm firm) : IPlans
{
    // Older versions are never read again
    private readonly Dictionary<Guid, Plan> _latest = [];

    public Task RequireAsync(Guid topicId, CancellationToken ct) =>
        firm.CallAsync((memory, _) => SetGate(memory, topicId, PlanGate.Required), ct);

    public Task<Plan> SaveAsync(Guid topicId, string title, string markdown, CancellationToken ct) => firm.CallAsync((memory, now) =>
    {
        memory.RequireTopic(topicId);
        var version = (_latest.GetValueOrDefault(topicId)?.Version ?? 0) + 1;

        // Never cut: the CEO approves what stands here
        var plan = new Plan(Guid.NewGuid(), topicId, version, EventText.Clean(title), SecretRedactor.Redact(markdown), now,
            Approved: null);
        _latest[topicId] = plan;
        SetGate(memory, topicId, PlanGate.Required);
        return plan;
    }, ct);

    public Task<bool> DecideAsync(Guid topicId, int version, bool approved, string? words, Guid deviceId, CancellationToken ct) =>
        firm.CallAsync((memory, now) =>
        {
            if (!_latest.TryGetValue(topicId, out var plan) || plan.Version != version || plan.Approved is not null) return false;

            _latest[topicId] = plan with { Approved = approved };
            if (approved) SetGate(memory, topicId, PlanGate.Approved);
            var decision = $"Plan, Fassung {version}: {(approved ? "freigegeben" : "abgelehnt")}.";
            var text = words is null ? decision : $"{decision} {words}";
            memory.Write(new NewMessage(MessageTarget.Topic(topicId), MessageSender.Ceo, text) { DeviceId = deviceId }, now);
            return true;
        }, ct);

    public Task<Plan?> FindLatestAsync(Guid topicId, CancellationToken ct) =>
        firm.CallAsync((_, _) => _latest.GetValueOrDefault(topicId), ct);

    private static void SetGate(FirmMemory memory, Guid topicId, PlanGate gate) =>
        memory.Topics[topicId] = memory.RequireTopic(topicId) with { Plan = gate };
}
