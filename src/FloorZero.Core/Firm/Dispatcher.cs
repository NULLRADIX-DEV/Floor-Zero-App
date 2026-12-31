namespace FloorZero.Core.Firm;

public sealed record LiveWork(IReadOnlySet<Guid> Orders, IReadOnlySet<Guid> Topics, IReadOnlySet<Guid> People);

public static class Dispatcher
{
    private static readonly TimeSpan SilentDevice = TimeSpan.FromSeconds(60);

    public static IReadOnlyList<DispatchStep> Next(FirmSnapshot firm, Guid deviceId, LiveWork live, decimal topicBudgetUsd)
    {
        var all = firm.Orders.DistinctBy(o => o.Id).ToList();
        var orders = all.Where(o => o.DeviceId == deviceId).ToList();
        if (firm.AlarmOpen)
        {
            return [.. orders.Where(o => o.State == OrderState.Running).Select(o => new ParkOrder(o.Id, ParkReason.Alarm))];
        }

        var byId = all.ToDictionary(o => o.Id);
        // Over budget counts as held before the hold is written
        var held = firm.Topics.Where(t => t.Held || IsSpent(firm, t, topicBudgetUsd)).Select(t => t.Id).ToHashSet();
        var free = firm.Topics.Select(t => t.Id).Where(id => !held.Contains(id)).ToHashSet();
        var planning = firm.Topics.Where(t => t.Plan == PlanGate.Required).Select(t => t.Id).ToHashSet();
        var steps = firm.Topics.Select(t => ForTopic(firm, t, deviceId, live, topicBudgetUsd)).OfType<DispatchStep>().ToList();
        foreach (var order in orders)
        {
            var step = order.State switch
            {
                OrderState.Running when held.Contains(order.TopicId) => new ParkOrder(order.Id, ParkReason.Budget),
                _ when IsOrphan(order, byId) => new CancelReview(order.Id),
                OrderState.Running when !live.Orders.Contains(order.Id) && free.Contains(order.TopicId) => new StartOrder(order.Id),
                OrderState.Parked when MayLeavePark(firm, order, held.Contains(order.TopicId)) => new RequeueOrder(order.Id),
                OrderState.NeedsCeo when !firm.AwaitingCeo.Contains(order.Id) || firm.Decided.Contains(order.Id)
                    || firm.CeoMail.Contains(order.Id) => new RequeueOrder(order.Id),
                OrderState.InReview => ForReview(firm, order, free.Contains(order.TopicId) && !planning.Contains(order.TopicId)),
                _ => (DispatchStep?)null,
            };
            if (step is not null)
            {
                steps.Add(step);
            }
        }

        var startable = orders.Where(o => free.Contains(o.TopicId) && !IsOrphan(o, byId)
            && !(o.Kind == OrderKind.Work && planning.Contains(o.TopicId)));
        steps.AddRange(Starts(firm, startable, live));
        return steps;
    }

    // A review whose order moved on
    private static bool IsOrphan(Order order, Dictionary<Guid, Order> byId) =>
        order.Kind == OrderKind.Review && !OrderFlow.IsFinished(order.State)
        && !(order.ParentId is { } id && byId.GetValueOrDefault(id) is { } reviewed && OrderFlow.IsReviewing(order, reviewed));

    // A started order keeps its real folder until it is finished
    private static bool FolderBusy(Order other, Order order) =>
        other.Id != order.Id && order.Folder is not null && other.SessionId is not null && !OrderFlow.IsFinished(other.State)
        && other.DeviceId == order.DeviceId && string.Equals(other.Folder, order.Folder, FolderPath.Comparison);

    private static bool IsSpent(FirmSnapshot firm, Topic topic, decimal budgetUsd) =>
        firm.Spent.TryGetValue(topic.Id, out var spent) && spent >= budgetUsd;

    private static bool IsDue(FirmSnapshot firm, DateTimeOffset? notBefore) => notBefore is null || notBefore <= firm.Now;

    private static DispatchStep? ForTopic(FirmSnapshot firm, Topic topic, Guid deviceId, LiveWork live, decimal budgetUsd)
    {
        var local = topic.DeviceId == deviceId;
        // Orders here are parked even while the device of the topic is off, so the CEO has to hear it from here
        if (!topic.Held && IsSpent(firm, topic, budgetUsd)
            && (local || firm.Orders.Any(o => o.TopicId == topic.Id && o.DeviceId == deviceId && !OrderFlow.IsFinished(o.State))))
        {
            return new HoldTopic(topic.Id);
        }

        if (!local)
        {
            var silent = !firm.DevicesSeen.TryGetValue(topic.DeviceId, out var seen) || firm.Now - seen >= SilentDevice;
            return silent && firm.CalledHere.Contains(topic.Id) ? new TakeTopic(topic.Id) : null;
        }

        var called = firm.Mail.ContainsKey(topic.Id) || firm.Decided.Contains(topic.Id) || firm.Interrupted.Contains(topic.Id);
        return called && !topic.Held && !live.Topics.Contains(topic.Id) && IsDue(firm, topic.NotBefore)
            ? new WakeTopic(topic.Id)
            : null;
    }

    private static bool MayLeavePark(FirmSnapshot firm, Order order, bool held) => order.ParkReason switch
    {
        ParkReason.Alarm or ParkReason.Stopped => true,
        ParkReason.Accounts or ParkReason.Offline => IsDue(firm, order.NotBefore),
        ParkReason.Budget => !held,
        ParkReason.Stuck => OrderFlow.HasNewerMail(order, firm.Mail),
        ParkReason.Orders => firm.Mail.ContainsKey(order.Id) || !OrderFlow.HasOpenOrders(order, firm.Orders, firm.Mail),
        null => true,
        _ => false,
    };

    private static DispatchStep? ForReview(FirmSnapshot firm, Order order, bool mayMerge)
    {
        if (firm.Mail.ContainsKey(order.Id))
        {
            return new RequeueOrder(order.Id);
        }

        if (order.Commit is null)
        {
            return new RequeueOrder(order.Id);
        }

        var checks = Enum.GetValues<ReviewCheck>()
            .Select(check => (Check: check, State: ReviewState.Of(check, order, firm.Orders, firm.WordAt.GetValueOrDefault(order.Id)))).ToList();
        var findings = checks.Where(c => c.State.Standing == ReviewStanding.Changes).Select(c => c.State.Review!.Id).ToList();
        if (findings.Count > 0)
        {
            return new SendBack(order.Id, findings);
        }

        foreach (var (check, (standing, _)) in checks)
        {
            if (standing == ReviewStanding.Missing)
            {
                return new OpenReview(order.Id, check);
            }
        }

        return mayMerge && checks.All(c => c.State.Standing == ReviewStanding.Passed) ? new MergeOrder(order.Id) : null;
    }

    // Oldest first, one per person
    private static IEnumerable<DispatchStep> Starts(FirmSnapshot firm, IEnumerable<Order> startable, LiveWork live)
    {
        var busy = firm.Orders.Where(o => o.State == OrderState.Running).Select(o => o.PersonId).Concat(live.People).ToHashSet();
        return startable
            .Where(o => o.State == OrderState.Waiting && !live.Orders.Contains(o.Id) && !busy.Contains(o.PersonId)
                && IsDue(firm, o.NotBefore) && !firm.Orders.Any(other => FolderBusy(other, o)))
            .OrderBy(o => o.CreatedAt).ThenBy(o => o.Number)
            .DistinctBy(o => o.PersonId)
            .Select(o => new StartOrder(o.Id));
    }
}
