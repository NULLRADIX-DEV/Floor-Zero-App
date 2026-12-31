using FloorZero.Core.Firm;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FirmSamples;

namespace FloorZero.Tests.Firm;

public sealed class DispatcherTests
{
    private const decimal Budget = 50m;

    private static readonly Topic Shop = FirmSamples.Topic();

    private static FirmSnapshot Firm(params Order[] orders) => new(Now, AlarmOpen: false, [], [Shop], orders);

    private static IReadOnlyList<DispatchStep> Next(FirmSnapshot firm, LiveWork? live = null) =>
        Dispatcher.Next(firm, Here, live ?? Live(), Budget);

    private static LiveWork Live(Guid[]? orders = null, Guid[]? topics = null, Guid[]? people = null) =>
        new(Set(orders ?? []), Set(topics ?? []), Set(people ?? []));

    private static HashSet<Guid> Set(params Guid[] ids) => [.. ids];

    private static Dictionary<Guid, DateTimeOffset> At(Guid id, DateTimeOffset time) => new() { [id] = time };

    private static Dictionary<Guid, decimal> Spent(Topic topic, decimal usd) => new() { [topic.Id] = usd };

    private static Order Parked(ParkReason reason) => Order(Shop, OrderState.Parked) with { ParkReason = reason };

    private static Order InReview() => Order(Shop, OrderState.InReview) with { Commit = Commit };

    [Fact]
    public void Open_alarm_parks_running_orders_and_does_nothing_else()
    {
        var running = Order(Shop, OrderState.Running);
        var firm = Firm(running, Order(Shop), Parked(ParkReason.Stopped), InReview()) with
        {
            AlarmOpen = true,
            Spent = Spent(Shop, 99),
            Mail = At(Shop.Id, Now),
        };

        Assert.Equal([new ParkOrder(running.Id, ParkReason.Alarm)], Next(firm, Live(orders: [running.Id])));
    }

    [Fact]
    public void Spent_budget_holds_the_topic()
    {
        var firm = Firm() with { Spent = Spent(Shop, Budget) };

        Assert.Equal([new HoldTopic(Shop.Id)], Next(firm));
    }

    [Fact]
    public void Budget_not_reached_holds_nothing() => Assert.Empty(Next(Firm() with { Spent = Spent(Shop, Budget - 0.01m) }));

    [Fact]
    public void Held_topic_parks_its_running_orders()
    {
        var held = Shop with { Held = true };
        var running = Order(Shop, OrderState.Running);

        var steps = Next(Firm(running) with { Topics = [held] }, Live(orders: [running.Id]));

        Assert.Equal([new ParkOrder(running.Id, ParkReason.Budget)], steps);
    }

    [Fact]
    public void Held_topic_starts_nothing()
    {
        var held = Shop with { Held = true };
        var passed = InReview();
        var firm = Firm(Order(Shop), passed, Review(passed, ReviewCheck.Runs, ReviewVerdict.Passed),
            Review(passed, ReviewCheck.Logic, ReviewVerdict.Passed)) with
        {
            Topics = [held],
            Mail = At(held.Id, Now),
        };

        Assert.Empty(Next(firm));
    }

    [Fact]
    public void Spent_budget_starts_nothing_in_the_same_second()
    {
        var firm = Firm(Order(Shop)) with { Spent = Spent(Shop, Budget) };

        Assert.Equal([new HoldTopic(Shop.Id)], Next(firm));
    }

    [Fact]
    public void Running_order_that_is_not_live_starts()
    {
        var running = Order(Shop, OrderState.Running);

        Assert.Equal([new StartOrder(running.Id)], Next(Firm(running)));
    }

    [Fact]
    public void Live_order_is_not_started_twice()
    {
        var running = Order(Shop, OrderState.Running);
        var waiting = Order(Shop);

        Assert.Empty(Next(Firm(running, waiting), Live(orders: [running.Id, waiting.Id])));
    }

    [Theory]
    [InlineData(ParkReason.Alarm)]
    [InlineData(ParkReason.Stopped)]
    public void Parked_by_alarm_or_stop_is_requeued(ParkReason reason)
    {
        var parked = Parked(reason);

        Assert.Equal([new RequeueOrder(parked.Id)], Next(Firm(parked)));
    }

    [Theory]
    [InlineData(ParkReason.Accounts)]
    [InlineData(ParkReason.Offline)]
    public void Parked_for_accounts_or_offline_is_requeued_when_the_time_is_over(ParkReason reason)
    {
        var parked = Parked(reason) with { NotBefore = Now };

        Assert.Equal([new RequeueOrder(parked.Id)], Next(Firm(parked)));
        Assert.Empty(Next(Firm(parked with { NotBefore = Now.AddSeconds(1) })));
    }

    [Fact]
    public void Parked_for_budget_is_requeued_when_the_topic_is_free()
    {
        var parked = Parked(ParkReason.Budget);

        Assert.Equal([new RequeueOrder(parked.Id)], Next(Firm(parked)));
        Assert.Empty(Next(Firm(parked) with { Topics = [Shop with { Held = true }] }));
    }

    [Fact]
    public void Stuck_order_is_requeued_by_newer_mail()
    {
        var parked = Parked(ParkReason.Stuck);

        var steps = Next(Firm(parked) with { Mail = At(parked.Id, parked.ChangedAt.AddSeconds(1)) });

        Assert.Equal([new RequeueOrder(parked.Id)], steps);
    }

    [Fact]
    public void Unread_message_of_a_failed_run_does_not_restart_it()
    {
        var parked = Parked(ParkReason.Stuck);

        Assert.Empty(Next(Firm(parked) with { Mail = At(parked.Id, parked.ChangedAt) }));
        Assert.Empty(Next(Firm(parked)));
    }

    [Fact]
    public void Waiting_manager_is_requeued_by_mail()
    {
        var lead = Parked(ParkReason.Orders);
        var below = Order(Shop) with { ParentId = lead.Id, DeviceId = Elsewhere };

        var steps = Next(Firm(lead, below) with { Mail = At(lead.Id, lead.ChangedAt.AddHours(-1)) });

        Assert.Equal([new RequeueOrder(lead.Id)], steps);
    }

    [Fact]
    public void Waiting_manager_is_requeued_when_nothing_below_is_open()
    {
        var lead = Parked(ParkReason.Orders);
        var below = Order(Shop) with { ParentId = lead.Id, DeviceId = Elsewhere };

        Assert.Empty(Next(Firm(lead, below)));
        Assert.Equal([new RequeueOrder(lead.Id)], Next(Firm(lead, below with { State = OrderState.Done })));
        Assert.Equal([new RequeueOrder(lead.Id)], Next(Firm(lead)));
    }

    [Fact]
    public void Question_that_is_gone_requeues_the_order()
    {
        var order = Order(Shop, OrderState.NeedsCeo);

        Assert.Equal([new RequeueOrder(order.Id)], Next(Firm(order)));
        Assert.Empty(Next(Firm(order) with { AwaitingCeo = Set(order.Id) }));
    }

    [Fact]
    public void Decision_requeues_the_order_that_needs_the_ceo()
    {
        var order = Order(Shop, OrderState.NeedsCeo);
        var firm = Firm(order) with { AwaitingCeo = Set(order.Id), Decided = Set(order.Id) };

        Assert.Equal([new RequeueOrder(order.Id)], Next(firm));
    }

    [Fact]
    public void Word_of_the_ceo_requeues_the_order_that_needs_him()
    {
        var order = Order(Shop, OrderState.NeedsCeo);
        var firm = Firm(order) with { AwaitingCeo = Set(order.Id), CeoMail = Set(order.Id) };

        Assert.Equal([new RequeueOrder(order.Id)], Next(firm));
    }

    [Fact]
    public void Merge_waits_for_a_message()
    {
        var order = InReview();
        var firm = Firm(order, Review(order, ReviewCheck.Runs, ReviewVerdict.Passed),
            Review(order, ReviewCheck.Logic, ReviewVerdict.Passed)) with
        {
            Mail = At(order.Id, Now),
        };

        Assert.Equal([new RequeueOrder(order.Id)], Next(firm));
    }

    [Fact]
    public void Changes_send_the_order_back()
    {
        var order = InReview();
        var finding = Review(order, ReviewCheck.Logic, ReviewVerdict.Changes);

        AssertSentBack(Next(Firm(order, finding)), order, finding);
    }

    [Fact]
    public void Missing_review_is_opened_one_at_a_time()
    {
        var order = InReview();

        Assert.Equal([new OpenReview(order.Id, ReviewCheck.Runs)], Next(Firm(order)));
        var steps = Next(Firm(order, Review(order, ReviewCheck.Runs) with { DeviceId = Elsewhere }));
        Assert.Equal([new OpenReview(order.Id, ReviewCheck.Logic)], steps);
    }

    [Fact]
    public void Open_reviews_are_waited_for()
    {
        var order = InReview();
        var runs = Review(order, ReviewCheck.Runs, ReviewVerdict.Passed);
        var logic = Review(order, ReviewCheck.Logic) with { DeviceId = Elsewhere };

        Assert.Empty(Next(Firm(order, runs, logic)));
    }

    [Fact]
    public void Both_checks_passed_merges()
    {
        var order = InReview();
        var firm = Firm(order, Review(order, ReviewCheck.Runs, ReviewVerdict.Passed),
            Review(order, ReviewCheck.Logic, ReviewVerdict.Passed));

        Assert.Equal([new MergeOrder(order.Id)], Next(firm));
    }

    [Fact]
    public void Oldest_waiting_order_of_a_person_starts()
    {
        var older = Order(Shop) with { CreatedAt = Now.AddHours(-5), Number = 9 };
        var newer = Order(Shop) with { PersonId = older.PersonId, Number = 3 };

        Assert.Equal([new StartOrder(older.Id)], Next(Firm(newer, older)));
    }

    [Fact]
    public void Order_that_has_to_wait_does_not_block_a_younger_one()
    {
        var older = Order(Shop) with { CreatedAt = Now.AddHours(-5), NotBefore = Now.AddMinutes(1) };
        var newer = Order(Shop) with { PersonId = older.PersonId };

        Assert.Equal([new StartOrder(newer.Id)], Next(Firm(older, newer)));
    }

    [Fact]
    public void Live_person_gets_nothing()
    {
        var order = Order(Shop);

        Assert.Empty(Next(Firm(order), Live(people: [order.PersonId])));
    }

    [Fact]
    public void Person_running_elsewhere_gets_nothing()
    {
        var order = Order(Shop);
        var other = Order(Shop, OrderState.Running) with { PersonId = order.PersonId, DeviceId = Elsewhere };

        Assert.Empty(Next(Firm(order, other)));
    }

    [Fact]
    public void Order_waits_for_the_plan_but_a_lead_does_not()
    {
        var planning = Shop with { Plan = PlanGate.Required };
        var work = Order(Shop);
        var lead = Order(Shop) with { Kind = OrderKind.Lead };

        Assert.Equal([new StartOrder(lead.Id)], Next(Firm(work, lead) with { Topics = [planning] }));
        Assert.Equal([new StartOrder(work.Id)], Next(Firm(work) with { Topics = [Shop with { Plan = PlanGate.Approved }] }));
    }

    [Fact]
    public void Order_of_another_device_is_never_started()
    {
        var firm = Firm(Order(Shop) with { DeviceId = Elsewhere }, Order(Shop, OrderState.Running) with { DeviceId = Elsewhere },
            Parked(ParkReason.Stopped) with { DeviceId = Elsewhere });

        Assert.Empty(Next(firm));
    }

    [Fact]
    public void Mail_wakes_the_topic() => Assert.Equal([new WakeTopic(Shop.Id)], Next(Firm() with { Mail = At(Shop.Id, Now) }));

    [Fact]
    public void Decision_wakes_the_topic() => Assert.Equal([new WakeTopic(Shop.Id)], Next(Firm() with { Decided = Set(Shop.Id) }));

    [Fact]
    public void Interrupted_topic_is_woken() =>
        Assert.Equal([new WakeTopic(Shop.Id)], Next(Firm() with { Interrupted = Set(Shop.Id) }));

    [Fact]
    public void Live_held_or_delayed_topic_is_not_woken()
    {
        var firm = Firm() with { Mail = At(Shop.Id, Now) };

        Assert.Empty(Next(firm, Live(topics: [Shop.Id])));
        Assert.Empty(Next(firm with { Topics = [Shop with { Held = true }] }));
        Assert.Empty(Next(firm with { Topics = [Shop with { NotBefore = Now.AddSeconds(1) }] }));
    }

    [Theory]
    [InlineData(60, true)]
    [InlineData(59, false)]
    public void Topic_of_a_silent_device_is_taken(int silentSeconds, bool taken)
    {
        var away = Shop with { DeviceId = Elsewhere };
        var firm = Firm() with
        {
            Topics = [away],
            CalledHere = Set(away.Id),
            Mail = At(away.Id, Now),
            DevicesSeen = At(Elsewhere, Now.AddSeconds(-silentSeconds)),
        };

        Assert.Equal(taken ? [new TakeTopic(away.Id)] : [], Next(firm));
    }

    [Fact]
    public void Topic_of_another_device_is_left_alone_unless_called_here()
    {
        var away = Shop with { DeviceId = Elsewhere };
        var firm = Firm() with { Topics = [away], Mail = At(away.Id, Now), Spent = Spent(away, Budget) };

        Assert.Empty(Next(firm));
    }

    private static Order[] Passed(Order order) =>
    [
        Review(order, ReviewCheck.Runs, ReviewVerdict.Passed, order.Commit!),
        Review(order, ReviewCheck.Logic, ReviewVerdict.Passed, order.Commit!),
    ];

    [Fact]
    public void Reviews_of_another_order_do_not_merge()
    {
        var order = InReview();
        var other = order with { Id = Guid.NewGuid() };

        Assert.Equal([new OpenReview(order.Id, ReviewCheck.Runs)], Next(Firm([order, .. Passed(other)])));
    }

    [Fact]
    public void Reviews_of_an_older_commit_do_not_merge()
    {
        var order = InReview();
        var older = order with { Commit = new string('2', 40) };

        Assert.Equal([new OpenReview(order.Id, ReviewCheck.Runs)], Next(Firm([order, .. Passed(older)])));
    }

    [Fact]
    public void Changes_of_the_tester_send_back()
    {
        var order = InReview();
        var finding = Review(order, ReviewCheck.Runs, ReviewVerdict.Changes);

        var steps = Next(Firm(order, finding, Review(order, ReviewCheck.Logic, ReviewVerdict.Passed)));

        AssertSentBack(steps, order, finding);
    }

    [Fact]
    public void Reviews_do_not_wait_for_the_plan()
    {
        var order = InReview();
        var review = Review(order, ReviewCheck.Runs);

        var steps = Next(Firm(order, review) with { Topics = [Shop with { Plan = PlanGate.Required }] });

        Assert.Equal([new OpenReview(order.Id, ReviewCheck.Logic), new StartOrder(review.Id)], steps);
    }

    [Fact]
    public void Nothing_is_merged_while_the_topic_waits_for_a_plan()
    {
        var order = InReview();

        Assert.Empty(Next(Firm([order, .. Passed(order)]) with { Topics = [Shop with { Plan = PlanGate.Required }] }));
    }

    [Fact]
    public void Reviews_by_the_author_do_not_count()
    {
        var order = InReview();
        Order[] own = [.. Passed(order).Select(review => review with { PersonId = order.PersonId })];

        Assert.Equal([new OpenReview(order.Id, ReviewCheck.Runs)], Next(Firm([order, .. own])));
    }

    [Theory]
    [InlineData(OrderState.Waiting)]
    [InlineData(OrderState.Running)]
    [InlineData(OrderState.NeedsCeo)]
    [InlineData(OrderState.Parked)]
    public void Review_whose_order_left_the_review_is_cancelled(OrderState state)
    {
        var order = Order(Shop, OrderState.Parked) with { Commit = Commit, ParkReason = ParkReason.Stuck };
        var review = Review(order, ReviewCheck.Runs) with { State = state };

        var steps = Next(Firm(order, review), Live(orders: [review.Id]));

        Assert.Equal([new CancelReview(review.Id)], steps);
    }

    [Fact]
    public void Review_of_an_older_commit_is_cancelled()
    {
        var order = InReview();
        var old = Review(order, ReviewCheck.Runs, commit: new string('2', 40));

        Assert.Equal([new OpenReview(order.Id, ReviewCheck.Runs), new CancelReview(old.Id)], Next(Firm(order, old)));
    }

    [Fact]
    public void Review_of_a_finished_order_is_cancelled()
    {
        var review = Review(InReview(), ReviewCheck.Runs);

        Assert.Equal([new CancelReview(review.Id)], Next(Firm(review)));
    }

    [Fact]
    public void Finished_review_is_not_cancelled()
    {
        var order = Order(Shop, OrderState.Parked) with { ParkReason = ParkReason.Stuck };

        Assert.Empty(Next(Firm([order, .. Passed(order)])));
    }

    private static Order InFolder(string folder, OrderState state = OrderState.Waiting) =>
        Order(Shop, state) with { Place = OrderPlace.Folder, Folder = folder };

    private static Order Holder() =>
        InFolder(@"C:\work\shop", OrderState.Parked) with { ParkReason = ParkReason.Stuck, SessionId = Guid.NewGuid() };

    [Fact]
    public void Busy_folder_does_not_block_another_order()
    {
        var holder = Holder();
        var blocked = InFolder(@"C:\work\shop") with { CreatedAt = Now.AddHours(-5) };
        var free = Order(Shop) with { PersonId = blocked.PersonId };

        Assert.Equal([new StartOrder(free.Id)], Next(Firm(holder, blocked, free)));
    }

    [Fact]
    public void Folder_is_free_without_a_session_after_the_end_and_on_another_device()
    {
        var holder = Holder();
        var waiting = InFolder(@"C:\work\shop");
        Order[] harmless =
        [
            holder with { SessionId = null }, holder with { State = OrderState.Done }, holder with { DeviceId = Elsewhere },
        ];

        Assert.All(harmless, other => Assert.Equal([new StartOrder(waiting.Id)], Next(Firm(other, waiting))));
    }

    [Fact]
    public void Order_in_its_own_folder_starts_again()
    {
        var order = InFolder(@"C:\work\shop") with { SessionId = Guid.NewGuid() };

        Assert.Equal([new StartOrder(order.Id)], Next(Firm(order)));
    }

    [Fact]
    public void Spent_budget_holds_a_topic_of_another_device_with_orders_here()
    {
        var away = Shop with { DeviceId = Elsewhere };
        var running = Order(away, OrderState.Running);
        var firm = Firm(running) with { Topics = [away], Spent = Spent(away, Budget) };

        Assert.Equal([new HoldTopic(away.Id), new ParkOrder(running.Id, ParkReason.Budget)], Next(firm));
        Assert.Empty(Next(firm with { Orders = [running with { State = OrderState.Done }] }));
    }

    [Fact]
    public void Order_without_a_known_topic_is_neither_started_nor_merged()
    {
        var order = InReview();
        Order[] orders = [Order(Shop), Order(Shop, OrderState.Running), order, .. Passed(order)];

        Assert.Empty(Next(Firm(orders) with { Topics = [] }));
    }

    [Fact]
    public void In_review_without_a_commit_is_requeued()
    {
        var order = Order(Shop, OrderState.InReview);

        Assert.Equal([new RequeueOrder(order.Id)], Next(Firm(order)));
    }

    [Fact]
    public void Parked_without_a_reason_is_requeued()
    {
        var order = Order(Shop, OrderState.Parked);

        Assert.Equal([new RequeueOrder(order.Id)], Next(Firm(order)));
    }

    [Fact]
    public void Device_never_seen_counts_as_silent()
    {
        var away = Shop with { DeviceId = Elsewhere };

        Assert.Equal([new TakeTopic(away.Id)], Next(Firm() with { Topics = [away], CalledHere = Set(away.Id) }));
    }

    [Fact]
    public void Same_time_is_decided_by_the_number()
    {
        var first = Order(Shop) with { Number = 3 };
        var second = first with { Id = Guid.NewGuid(), Number = 4 };

        Assert.Equal([new StartOrder(first.Id)], Next(Firm(second, first)));
    }

    private static void AssertSentBack(IReadOnlyList<DispatchStep> steps, Order order, params Order[] findings)
    {
        var back = Assert.IsType<SendBack>(Assert.Single(steps));
        Assert.Equal(order.Id, back.OrderId);
        Assert.Equal(findings.Select(f => f.Id), back.ReviewIds);
    }

    [Fact]
    public void Findings_of_both_checks_go_back_together()
    {
        var order = InReview();
        var runs = Review(order, ReviewCheck.Runs, ReviewVerdict.Changes);
        var logic = Review(order, ReviewCheck.Logic, ReviewVerdict.Changes);

        AssertSentBack(Next(Firm(order, logic, runs)), order, runs, logic);
    }

    private static Order Manager() => Order(Shop, OrderState.Parked) with { Kind = OrderKind.Lead, ParkReason = ParkReason.Orders };

    [Fact]
    public void Manager_does_not_wait_for_a_stuck_order()
    {
        var manager = Manager();
        var stuck = Parked(ParkReason.Stuck) with { ParentId = manager.Id };

        Assert.Equal([new RequeueOrder(manager.Id)], Next(Firm(manager, stuck)));
    }

    [Fact]
    public void Manager_does_not_wait_for_an_order_whose_review_is_stuck()
    {
        var manager = Manager();
        var part = InReview() with { ParentId = manager.Id };
        var runs = Review(part, ReviewCheck.Runs) with { State = OrderState.Parked, ParkReason = ParkReason.Stuck };
        var logic = Review(part, ReviewCheck.Logic, ReviewVerdict.Passed);

        Assert.Equal([new RequeueOrder(manager.Id)], Next(Firm(manager, part, runs, logic)));
    }

    [Fact]
    public void Word_after_the_checks_is_reviewed_before_the_merge()
    {
        var order = InReview();
        var word = order.ChangedAt.AddMinutes(55);
        var firm = Firm([order, .. Passed(order)]) with { WordAt = At(order.Id, word) };

        Assert.Equal([new RequeueOrder(order.Id)], Next(firm with { Mail = At(order.Id, word) }));
        Assert.Equal([new OpenReview(order.Id, ReviewCheck.Runs)], Next(firm));
        Order[] later = [.. Passed(order).Select(r => r with { CreatedAt = word.AddSeconds(1), ChangedAt = word.AddSeconds(2) })];
        Assert.Equal([new MergeOrder(order.Id)], Next(firm with { Orders = [order, .. later] }));
    }

    [Fact]
    public void Refuted_finding_leaves_the_passed_check_alone()
    {
        var order = InReview();
        var finding = Review(order, ReviewCheck.Runs, ReviewVerdict.Changes) with { ChangedAt = order.ChangedAt.AddSeconds(-1) };
        var passed = Review(order, ReviewCheck.Logic, ReviewVerdict.Passed) with { ChangedAt = order.ChangedAt.AddSeconds(-1) };

        Assert.Equal([new OpenReview(order.Id, ReviewCheck.Runs)], Next(Firm(order, finding, passed)));
    }

    [Fact]
    public void Order_that_comes_twice_gets_one_step()
    {
        var waiting = Order(Shop);
        var running = Order(Shop, OrderState.Running);

        var steps = Next(Firm(waiting, running, waiting, running));

        Assert.Equal([new StartOrder(running.Id), new StartOrder(waiting.Id)], steps);
    }

    [Fact]
    public void Orders_of_another_topic_do_not_hold_a_topic_of_another_device()
    {
        var away = Shop with { DeviceId = Elsewhere };
        var firm = Firm(Order(Shop, OrderState.NeedsCeo)) with
        {
            Topics = [away, Shop with { Id = Guid.NewGuid() }],
            Spent = Spent(away, Budget),
        };
        firm = firm with { Orders = [firm.Orders[0] with { TopicId = firm.Topics[1].Id }], AwaitingCeo = Set(firm.Orders[0].Id) };

        Assert.Empty(Next(firm));
    }

    [Fact]
    public void Word_to_another_order_leaves_the_checks_alone()
    {
        var order = InReview();
        var firm = Firm([order, .. Passed(order)]) with { WordAt = At(Guid.NewGuid(), Now) };

        Assert.Equal([new MergeOrder(order.Id)], Next(firm));
    }
}
