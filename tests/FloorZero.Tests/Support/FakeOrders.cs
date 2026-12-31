using FloorZero.Core;
using FloorZero.Core.Firm;
using FloorZero.Core.Repos;
using FloorZero.Core.Text;

namespace FloorZero.Tests.Support;

internal sealed class FakeOrders(FakeFirm firm, FakeProjects projects) : IOrders
{
    public Task<Order?> CreateAsync(NewOrder order, CancellationToken ct) => firm.CallAsync((memory, now) =>
    {
        memory.RequireTopic(order.TopicId);
        memory.RequirePerson(order.PersonId);
        memory.RequirePerson(order.DelegatedBy);
        projects.Require(order.ProjectId);
        if (order.ParentId is { } parent && OrderFlow.IsFinished(memory.RequireOrder(parent).State)) return null;

        var title = EventText.Clean(order.Title);
        var open = memory.Orders.Values.FirstOrDefault(row => !OrderFlow.IsFinished(row.State) && row.TopicId == order.TopicId
            && row.ParentId == order.ParentId && row.PersonId == order.PersonId && row.Title == title
            && row.Check == order.Check && row.Commit == order.Commit);
        if (open is not null) return open;

        var created = new Order(Guid.NewGuid(), memory.NextNumber(), order.TopicId, order.ParentId, order.Kind, order.Place,
            order.ProjectId, order.Folder, order.DeviceId, order.PersonId, order.DelegatedBy, title,
            EventText.Clean(order.CeoText), EventText.Clean(order.Brief), OrderState.Waiting, now, now)
        {
            Writable = [.. order.Writable],
            Check = order.Check,
            Commit = order.Commit,
        };
        memory.Orders.Add(created.Id, created);
        return created;
    }, ct);

    public Task<Order?> FindAsync(Guid id, CancellationToken ct) =>
        firm.CallAsync((memory, _) => memory.Orders.GetValueOrDefault(id), ct);

    public Task<Order?> FindAsync(long number, CancellationToken ct) =>
        firm.CallAsync((memory, _) => memory.Orders.Values.FirstOrDefault(order => order.Number == number), ct);

    public Task<IReadOnlyList<Order>> ListAsync(Guid topicId, CancellationToken ct) =>
        SelectAsync(order => order.TopicId == topicId, ct);

    public Task<IReadOnlyList<Order>> ListUncheckedAsync(CancellationToken ct) =>
        SelectAsync(order => order.State == OrderState.Done, ct);

    public Task<IReadOnlyList<Order>> ReviewsAsync(Guid orderId, CancellationToken ct) =>
        SelectAsync(order => order.ParentId == orderId && order.Kind == OrderKind.Review, ct);

    public Task<IReadOnlySet<Guid>> InvolvedAsync(Guid orderId, CancellationToken ct) => firm.CallAsync<IReadOnlySet<Guid>>(
        (memory, _) => memory.Sessions.Values.Where(session => session.Owner.OrderId == orderId)
            .Select(session => session.Owner.PersonId).OfType<Guid>().ToHashSet(),
        ct);

    public Task<bool> ClaimAsync(Guid orderId, Guid deviceId, Guid sessionId, CancellationToken ct) => firm.CallAsync((memory, now) =>
    {
        if (!memory.Orders.TryGetValue(orderId, out var order) || order.State != OrderState.Waiting || order.DeviceId != deviceId
            || Others(memory, order).Any(other => PersonBusy(other, order) || FolderBusy(other, order)))
            return false;

        memory.Orders[orderId] = order with
        {
            State = OrderState.Running,
            SessionId = sessionId,
            ParkReason = null,
            NotBefore = null,
            ChangedAt = now,
        };
        return true;
    }, ct);

    public Task<bool> ApplyAsync(Guid orderId, Guid? sessionId, OrderState expected, OrderChange change, CancellationToken ct) =>
        firm.CallAsync((memory, now) =>
        {
            if (!memory.Orders.TryGetValue(orderId, out var order) || order.State != expected
                || (sessionId is not null && order.SessionId != sessionId))
                return false;

            var changed = order with
            {
                State = change.State,
                ParkReason = change.ParkReason,
                NotBefore = change.NotBefore is { } until ? FirmMemory.AsStored(until) : null,
                Branch = change.Branch ?? order.Branch,
                BaseBranch = change.BaseBranch ?? order.BaseBranch,
                Commit = change.Commit ?? order.Commit,
                PullRequest = change.PullRequest ?? order.PullRequest,
                Proof = change.Proof is { } proof ? EventText.Clean(proof) : order.Proof,
                Verdict = change.Verdict ?? order.Verdict,
                Reminders = change.Reminders ?? order.Reminders,
                Rounds = change.Rounds ?? order.Rounds,
                ChangedAt = now,
            };

            // All or nothing: what the database would refuse, before the first write
            if (Others(memory, changed).Any(other => (changed.State == OrderState.Running && PersonBusy(other, changed))
                || (HoldsFolder(changed) && FolderBusy(other, changed))))
                throw new FakeDbException("Person or folder is busy.");
            foreach (var message in change.Messages) memory.Require(message);

            memory.Orders[orderId] = changed;
            if (change.Question is { } text)
                memory.Ask(new NewQuestion(order.TopicId, orderId, order.PersonId, text, [], Blocking: true), now);
            foreach (var message in change.Messages) memory.Write(message, now);
            if (OrderFlow.IsFinished(changed.State)) memory.Close(changed);
            return true;
        }, ct);

    public Task<bool> CancelAsync(Guid orderId, CancellationToken ct) => firm.CallAsync((memory, now) =>
    {
        if (!memory.Orders.TryGetValue(orderId, out var order) || OrderFlow.IsFinished(order.State)) return false;
        Cancel(memory, order, now);
        return true;
    }, ct);

    private static void Cancel(FirmMemory memory, Order order, DateTimeOffset now)
    {
        if (!OrderFlow.IsFinished(order.State))
        {
            var cancelled = order with { State = OrderState.Cancelled, ParkReason = null, NotBefore = null, ChangedAt = now };
            memory.Orders[order.Id] = cancelled;
            memory.Close(cancelled);
        }

        foreach (var child in memory.Orders.Values.Where(child => child.ParentId == order.Id).ToList()) Cancel(memory, child, now);
    }

    private static IEnumerable<Order> Others(FirmMemory memory, Order order) =>
        memory.Orders.Values.Where(other => other.Id != order.Id);

    private static bool PersonBusy(Order other, Order order) =>
        other.State == OrderState.Running && other.PersonId == order.PersonId;

    // A started order keeps its real folder until it is finished
    private static bool HoldsFolder(Order order) =>
        order.Folder is not null && order.SessionId is not null && !OrderFlow.IsFinished(order.State);

    private static bool FolderBusy(Order other, Order order) =>
        order.Folder is not null && HoldsFolder(other) && other.DeviceId == order.DeviceId
        && string.Equals(RealPath.Resolve(other.Folder!), RealPath.Resolve(order.Folder), FolderPath.Comparison);

    private Task<IReadOnlyList<Order>> SelectAsync(Func<Order, bool> wanted, CancellationToken ct) =>
        firm.CallAsync<IReadOnlyList<Order>>((memory, _) => [.. memory.Orders.Values.Where(wanted).OrderBy(order => order.Number)], ct);
}
