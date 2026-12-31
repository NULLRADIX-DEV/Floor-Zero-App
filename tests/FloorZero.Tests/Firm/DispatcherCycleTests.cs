using System.Text.Json;
using FloorZero.Core.Firm;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FirmSamples;

namespace FloorZero.Tests.Firm;

public sealed class DispatcherCycleTests
{
    private const decimal Budget = 50m;

    [Fact]
    public void No_snapshot_repeats_without_a_message_a_session_or_time()
    {
        for (var seed = 0; seed < 200; seed++) Run(new Random(seed), seed);
    }

    private static void Run(Random random, int seed)
    {
        var firm = Snapshot(random);
        var live = new LiveWork(new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>());
        var seen = new HashSet<string>();
        while (true)
        {
            Assert.True(seen.Add(Print(firm, live)), $"seed {seed} repeats a snapshot");
            var steps = Dispatcher.Next(firm, Here, live, Budget);
            if (steps.Count == 0) return;
            foreach (var step in steps) (firm, live) = Apply(firm, live, step, seed);
            Assert.True(seen.Count < 100, $"seed {seed} never comes to rest");
        }
    }

    private static (FirmSnapshot, LiveWork) Apply(FirmSnapshot firm, LiveWork live, DispatchStep step, int seed) => step switch
    {
        StartOrder start => Start(firm, live, firm.Orders.Single(o => o.Id == start.OrderId), seed),
        WakeTopic wake => (firm, live with { Topics = new HashSet<Guid>(live.Topics) { wake.TopicId } }),
        HoldTopic hold => (Change(firm, hold.TopicId, t => t with { Held = true }), live),
        TakeTopic take => (Change(firm, take.TopicId, t => t with { DeviceId = Here, SessionId = null }), live),
        ParkOrder park => (Write(firm, park.OrderId, new OrderChange(OrderState.Parked) { ParkReason = park.Reason }, seed), live),
        RequeueOrder requeue => (Write(firm, requeue.OrderId, new OrderChange(OrderState.Waiting), seed), live),
        MergeOrder merge => (Write(firm, merge.OrderId, new OrderChange(OrderState.Done), seed), live),
        SendBack back => (Write(firm, back.OrderId,
            OrderFlow.SentBack(firm.Orders.Single(o => o.Id == back.OrderId), "Kai", "Befund"), seed), live),
        CancelReview cancel => (Write(firm, cancel.OrderId, new OrderChange(OrderState.Cancelled), seed), live),
        OpenReview open => (Open(firm, open), live),
        _ => throw new InvalidOperationException(step.ToString()),
    };

    private static (FirmSnapshot, LiveWork) Start(FirmSnapshot firm, LiveWork live, Order order, int seed)
    {
        Assert.DoesNotContain(order.Id, live.Orders);
        var started = order.State == OrderState.Running ? firm : Write(firm, order.Id, new OrderChange(OrderState.Running), seed);
        return (started, live with
        {
            Orders = new HashSet<Guid>(live.Orders) { order.Id },
            People = new HashSet<Guid>(live.People) { order.PersonId },
        });
    }

    private static FirmSnapshot Write(FirmSnapshot firm, Guid orderId, OrderChange change, int seed)
    {
        var order = firm.Orders.Single(o => o.Id == orderId);
        Assert.True(OrderFlow.Allows(order.State, change.State), $"seed {seed}: {order.State} to {change.State}");
        var written = order with
        {
            State = change.State,
            ParkReason = change.ParkReason,
            NotBefore = change.NotBefore,
            Rounds = change.Rounds ?? order.Rounds,
            ChangedAt = firm.Now,
        };
        var mail = new Dictionary<Guid, DateTimeOffset>(firm.Mail);
        foreach (var message in change.Messages) mail[(message.Target.OrderId ?? message.Target.TopicId)!.Value] = firm.Now;
        return firm with { Orders = [.. firm.Orders.Select(o => o.Id == orderId ? written : o)], Mail = mail };
    }

    private static FirmSnapshot Change(FirmSnapshot firm, Guid topicId, Func<Topic, Topic> change) =>
        firm with { Topics = [.. firm.Topics.Select(t => t.Id == topicId ? change(t) : t)] };

    private static FirmSnapshot Open(FirmSnapshot firm, OpenReview open)
    {
        var order = firm.Orders.Single(o => o.Id == open.OrderId);
        var review = Review(order, open.Check, commit: order.Commit!) with { CreatedAt = firm.Now };
        return firm with { Orders = [.. firm.Orders, review] };
    }

    private static string Print(FirmSnapshot firm, LiveWork live) =>
        JsonSerializer.Serialize(new { firm.Topics, firm.Orders, firm.Mail, live });

    private static FirmSnapshot Snapshot(Random random)
    {
        Guid[] people = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        var topics = Enumerable.Range(0, random.Next(1, 4)).Select(_ => FirmSamples.Topic() with
        {
            DeviceId = Maybe(random, 4) ? Elsewhere : Here,
            Held = Maybe(random, 5),
            Plan = Pick<PlanGate>(random),
        }).ToList();
        var orders = new List<Order>();
        for (var i = random.Next(0, 9); i > 0; i--)
        {
            var topic = topics[random.Next(topics.Count)];
            var state = Pick<OrderState>(random);
            var order = Order(topic, state) with
            {
                PersonId = people[random.Next(people.Length)],
                Kind = Maybe(random, 4) ? OrderKind.Lead : OrderKind.Work,
                DeviceId = Maybe(random, 5) ? Elsewhere : Here,
                ParentId = orders.Count > 0 && Maybe(random, 3) ? orders[random.Next(orders.Count)].Id : null,
                ParkReason = state == OrderState.Parked ? Pick<ParkReason>(random) : null,
                NotBefore = Maybe(random, 4) ? Now.AddMinutes(random.Next(-2, 3)) : null,
                Commit = Commit,
                Rounds = random.Next(0, 7),
                CreatedAt = Now.AddMinutes(-random.Next(60, 600)),
            };
            orders.Add(order);
            if (state != OrderState.InReview && !Maybe(random, 4)) continue;
            foreach (var check in Enum.GetValues<ReviewCheck>().Where(_ => Maybe(random, 2)))
            {
                ReviewVerdict? verdict = Maybe(random, 3) ? null : Pick<ReviewVerdict>(random);
                var review = Review(order, check, verdict);
                orders.Add(verdict is null && Maybe(random, 3)
                    ? review with { State = OrderState.Parked, ParkReason = ParkReason.Stuck }
                    : review);
            }
        }

        var ids = orders.Select(o => o.Id).Concat(topics.Select(t => t.Id)).ToList();
        return new FirmSnapshot(Now, AlarmOpen: Maybe(random, 10), [], topics, orders)
        {
            Mail = Some(random, ids, 4).ToDictionary(id => id, _ => Now.AddMinutes(-random.Next(0, 180))),
            WordAt = Some(random, ids, 4).ToDictionary(id => id, _ => Now.AddMinutes(-random.Next(0, 180))),
            CeoMail = Some(random, ids, 6).ToHashSet(),
            CalledHere = Some(random, ids, 2).ToHashSet(),
            AwaitingCeo = Some(random, ids, 2).ToHashSet(),
            Decided = Some(random, ids, 6).ToHashSet(),
            Interrupted = Some(random, ids, 6).ToHashSet(),
            Spent = topics.Where(_ => Maybe(random, 5)).ToDictionary(t => t.Id, _ => Budget),
            DevicesSeen = new Dictionary<Guid, DateTimeOffset> { [Elsewhere] = Now.AddSeconds(-random.Next(0, 120)) },
        };
    }

    private static bool Maybe(Random random, int oneIn) => random.Next(oneIn) == 0;

    private static T Pick<T>(Random random) where T : struct, Enum => Enum.GetValues<T>()[random.Next(Enum.GetValues<T>().Length)];

    private static List<Guid> Some(Random random, List<Guid> ids, int oneIn) => [.. ids.Where(_ => Maybe(random, oneIn))];
}
