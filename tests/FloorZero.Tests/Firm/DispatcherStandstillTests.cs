using FloorZero.Core.Firm;
using static FloorZero.Tests.Support.FirmSamples;

namespace FloorZero.Tests.Firm;

public sealed class DispatcherStandstillTests
{
    [Flags]
    private enum Facts
    {
        None = 0,
        Live = 1,
        PersonLive = 2,
        PersonElsewhere = 4,
        Held = 8,
        Spent = 16,
        Planning = 32,
        Later = 64,
        AwaitingCeo = 128,
        Decided = 256,
        CeoMail = 512,
        FolderTaken = 1024,
        Word = 2048,
        ReviewedOrder = 4096,
    }

    private enum Sent { Nothing, Before, After }

    // What a waiting manager has below him. Only the first two still move
    private enum Below { Open, StuckWithMail, Stuck, ReviewStuck, Nothing }

    private sealed record Case(Order Order, Sent Mail, Below Below, Facts Facts, ReviewVerdict?[]? Runs, ReviewVerdict?[]? Logic)
    {
        public bool Has(Facts fact) => (Facts & fact) != 0;
    }

    [Fact]
    public void Who_stands_still_is_finished_or_waits_for_somebody_or_gets_a_step()
    {
        var topic = FloorZero.Tests.Support.FirmSamples.Topic();
        foreach (var order in Orders(topic))
        {
            var belows = order.ParkReason == ParkReason.Orders ? Enum.GetValues<Below>() : [Below.Nothing];
            foreach (var (runs, logic, below) in Reviews(order).SelectMany(r => belows.Select(b => (r.Item1, r.Item2, b))))
            {
                for (var bits = 0; bits < (int)Facts.ReviewedOrder * 2; bits++)
                {
                    foreach (var mail in Enum.GetValues<Sent>())
                    {
                        var one = new Case(order, mail, below, (Facts)bits, runs, logic);
                        if (one.Has(Facts.ReviewedOrder) && order.Kind != OrderKind.Review) continue;
                        Check(topic, one);
                    }
                }
            }
        }
    }

    private static IEnumerable<Order> Orders(Topic topic)
    {
        foreach (var kind in Enum.GetValues<OrderKind>())
        {
            foreach (var state in Enum.GetValues<OrderState>())
            {
                var order = Order(topic, state) with { Kind = kind, Folder = @"C:\work\shop" };
                if (kind == OrderKind.Review) order = order with { ParentId = Guid.NewGuid(), Commit = Commit };
                if (state == OrderState.InReview)
                {
                    yield return order with { Commit = null };
                    yield return order with { Commit = Commit };
                }
                else if (state == OrderState.Parked)
                {
                    yield return order;
                    foreach (var reason in Enum.GetValues<ParkReason>()) yield return order with { ParkReason = reason };
                }
                else
                {
                    yield return order;
                }
            }
        }
    }

    // Null: no review of this check. An array of one: its verdict
    private static IEnumerable<(ReviewVerdict?[]?, ReviewVerdict?[]?)> Reviews(Order order)
    {
        if (order.State != OrderState.InReview || order.Commit is null) return [(null, null)];
        ReviewVerdict?[]?[] each = [null, [null], [ReviewVerdict.Passed], [ReviewVerdict.Changes]];
        return each.SelectMany(runs => each.Select(logic => (runs, logic)));
    }

    private static void Check(Topic topic, Case one)
    {
        var order = one.Order with { NotBefore = one.Has(Facts.Later) ? Now.AddMinutes(1) : null };
        List<Order> orders = [order];
        if (one.Has(Facts.PersonElsewhere))
        {
            orders.Add(Order(topic, OrderState.Running) with { PersonId = order.PersonId, DeviceId = Elsewhere });
        }

        if (one.Has(Facts.FolderTaken))
        {
            orders.Add(Order(topic, OrderState.NeedsCeo) with
            {
                DeviceId = Here,
                Folder = order.Folder,
                SessionId = Guid.NewGuid(),
            });
        }

        orders.AddRange(Parts(topic, order, one.Below));
        if (one.Has(Facts.ReviewedOrder))
        {
            orders.Add(Order(topic, OrderState.InReview) with { Id = order.ParentId!.Value, DeviceId = Elsewhere, Commit = Commit });
        }

        if (one.Runs is [var runs]) orders.Add(Review(order, ReviewCheck.Runs, runs) with { DeviceId = Elsewhere });
        if (one.Logic is [var logic]) orders.Add(Review(order, ReviewCheck.Logic, logic) with { DeviceId = Elsewhere });

        var shop = topic with { Held = one.Has(Facts.Held), Plan = one.Has(Facts.Planning) ? PlanGate.Required : PlanGate.None };
        var sent = orders.Where(o => one.Below == Below.StuckWithMail && o.ParentId == order.Id)
            .ToDictionary(o => o.Id, o => o.ChangedAt.AddSeconds(1));
        if (one.Mail != Sent.Nothing) sent[order.Id] = order.ChangedAt.AddSeconds(one.Mail == Sent.After ? 1 : -1);
        var firm = new FirmSnapshot(Now, AlarmOpen: false, [], [shop], orders)
        {
            WordAt = one.Has(Facts.Word) ? new Dictionary<Guid, DateTimeOffset> { [order.Id] = Now } : new(),
            Mail = sent,
            AwaitingCeo = Set(one, Facts.AwaitingCeo),
            Decided = Set(one, Facts.Decided),
            CeoMail = Set(one, Facts.CeoMail),
            Spent = one.Has(Facts.Spent) ? new Dictionary<Guid, decimal> { [shop.Id] = 50 } : new Dictionary<Guid, decimal>(),
        };
        var live = new LiveWork(Set(one, Facts.Live), new HashSet<Guid>(),
            one.Has(Facts.PersonLive) ? new HashSet<Guid> { order.PersonId } : []);

        var steps = Dispatcher.Next(firm, Here, live, 50);

        Assert.True(OrderFlow.IsFinished(order.State) || steps.Any(step => Concerns(step, order)) || Waits(one, order),
            $"{order.Kind} {order.State} {order.ParkReason} {order.Commit} {one.Facts} {one.Mail} {one.Below} stands still");
    }

    private static IEnumerable<Order> Parts(Topic topic, Order manager, Below below)
    {
        if (below == Below.Nothing) return [];
        var part = Order(topic) with { ParentId = manager.Id, DeviceId = Elsewhere };
        var stuck = part with { State = OrderState.Parked, ParkReason = ParkReason.Stuck };
        if (below != Below.ReviewStuck) return [below == Below.Open ? part : stuck];
        var reviewed = part with { State = OrderState.InReview, Commit = Commit };
        var review = Review(reviewed, ReviewCheck.Runs) with { State = OrderState.Parked, ParkReason = ParkReason.Stuck };
        return [reviewed, review with { DeviceId = Elsewhere }];
    }

    private static HashSet<Guid> Set(Case one, Facts fact) => one.Has(fact) ? [one.Order.Id] : [];

    private static bool Concerns(DispatchStep step, Order order) => step switch
    {
        StartOrder s => s.OrderId == order.Id,
        CancelReview s => s.OrderId == order.Id,
        RequeueOrder s => s.OrderId == order.Id,
        ParkOrder s => s.OrderId == order.Id,
        OpenReview s => s.OrderId == order.Id,
        SendBack s => s.OrderId == order.Id,
        MergeOrder s => s.OrderId == order.Id,
        HoldTopic s => s.TopicId == order.TopicId,
        _ => false,
    };

    // Who or what the snapshot names as the one to move next
    private static bool Waits(Case one, Order order)
    {
        var held = one.Has(Facts.Held) || one.Has(Facts.Spent);
        var planning = one.Has(Facts.Planning);
        return order.State switch
        {
            OrderState.Running => one.Has(Facts.Live),
            OrderState.Waiting => one.Has(Facts.Live) || one.Has(Facts.PersonLive) || one.Has(Facts.PersonElsewhere)
                || one.Has(Facts.FolderTaken) || one.Has(Facts.Later) || held
                || (planning && order.Kind == OrderKind.Work),
            OrderState.NeedsCeo => one.Has(Facts.AwaitingCeo),
            OrderState.Parked => order.ParkReason switch
            {
                ParkReason.Accounts or ParkReason.Offline => one.Has(Facts.Later),
                ParkReason.Budget => held,
                // The delegator was told and answers with a message
                ParkReason.Stuck => one.Mail != Sent.After,
                ParkReason.Orders => one.Below is Below.Open or Below.StuckWithMail,
                _ => false,
            },
            OrderState.InReview => one.Runs is [null] || one.Logic is [null] || held || planning,
            _ => false,
        };
    }
}
