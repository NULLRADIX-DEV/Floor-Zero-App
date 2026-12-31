using FloorZero.Core.Firm;
using FloorZero.Core.Text;

namespace FloorZero.Tests.Support;

internal sealed class FakeTopics(FakeFirm firm) : ITopics
{
    public Task<Topic> CreateAsync(NewTopic topic, CancellationToken ct) => firm.CallAsync((memory, now) =>
    {
        var id = topic.Id ?? Guid.NewGuid();
        if (memory.Topics.TryGetValue(id, out var first)) return first;

        memory.RequirePerson(topic.PersonId);
        var created = new Topic(id, memory.NextNumber(), EventText.Clean(topic.Title), topic.PersonId, topic.DeviceId, topic.Plan);
        memory.Topics.Add(id, created);
        memory.Write(new NewMessage(MessageTarget.Topic(id), MessageSender.Ceo, topic.CeoText) { DeviceId = topic.DeviceId }, now);
        return created;
    }, ct);

    public Task<Topic?> FindAsync(Guid id, CancellationToken ct) =>
        firm.CallAsync((memory, _) => memory.Topics.GetValueOrDefault(id), ct);

    public Task<Topic?> FindAsync(long number, CancellationToken ct) =>
        firm.CallAsync((memory, _) => memory.Topics.Values.FirstOrDefault(topic => topic.Number == number), ct);

    public Task<IReadOnlyList<Topic>> ListAsync(int newest, CancellationToken ct) =>
        firm.CallAsync<IReadOnlyList<Topic>>(
            (memory, _) => [.. memory.Topics.Values.OrderByDescending(topic => topic.Number).Take(newest)], ct);

    public Task<bool> AttachSessionAsync(Guid topicId, Guid deviceId, Guid? expected, Guid sessionId, CancellationToken ct) =>
        ChangeAsync(topicId, topic => topic.DeviceId == deviceId && topic.SessionId == expected,
            topic => topic with { SessionId = sessionId }, ct);

    public Task<bool> TakeOverAsync(Guid topicId, Guid fromDevice, Guid toDevice, CancellationToken ct) =>
        ChangeAsync(topicId, topic => topic.DeviceId == fromDevice,
            topic => topic with { DeviceId = toDevice, SessionId = null }, ct);

    public Task<bool> HoldAsync(Guid topicId, string textForCeo, CancellationToken ct) => firm.CallAsync((memory, now) =>
    {
        if (!memory.Topics.TryGetValue(topicId, out var topic) || topic.Held) return false;

        memory.Topics[topicId] = topic with { Held = true };
        memory.Write(new NewMessage(MessageTarget.Topic(topicId), MessageSender.System, textForCeo) { ForCeo = true }, now);
        return true;
    }, ct);

    public Task DelayAsync(Guid topicId, DateTimeOffset until, CancellationToken ct) =>
        ChangeAsync(topicId, _ => true, topic => topic with { NotBefore = FirmMemory.AsStored(until) }, ct);

    private Task<bool> ChangeAsync(Guid topicId, Func<Topic, bool> allowed, Func<Topic, Topic> change, CancellationToken ct) =>
        firm.CallAsync((memory, _) =>
        {
            if (!memory.Topics.TryGetValue(topicId, out var topic) || !allowed(topic)) return false;
            memory.Topics[topicId] = change(topic);
            return true;
        }, ct);
}
