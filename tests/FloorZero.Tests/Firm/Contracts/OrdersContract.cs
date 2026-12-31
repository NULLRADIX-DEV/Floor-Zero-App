using System.Data.Common;
using FloorZero.Core.Firm;
using FloorZero.Core.Sessions;

namespace FloorZero.Tests.Firm.Contracts;

public abstract class OrdersContract : FirmContract
{
    public static TheoryData<OrderState> Finished => [OrderState.Done, OrderState.CheckedOff, OrderState.Cancelled];

    [Fact]
    public async Task Same_open_order_is_created_once()
    {
        var topic = await TopicAsync();
        var order = await NewOrderAsync(topic);

        var first = await CreateAsync(order);
        var second = await CreateAsync(order with { Brief = "Noch einmal." });
        NewOrder[] others =
        [
            order with { Title = "Kasse" },
            order with { Title = "warenkorb" },
            order with { PersonId = (await PersonAsync("frontend")).Id },
            order with { Check = ReviewCheck.Logic },
            order with { Commit = new string('b', 40) },
            order with { ParentId = first.Id },
            order with { TopicId = (await TopicAsync()).Id },
        ];
        var ids = new List<Guid> { first.Id };
        foreach (var other in others) ids.Add((await CreateAsync(other)).Id);
        await RunningAsync(first);

        Assert.Equal(first.Id, second.Id);
        Assert.Distinct(ids);
        Assert.Equal((OrderState.Waiting, first.CreatedAt), (first.State, first.ChangedAt));
        Assert.Equal(first.Id, (await CreateAsync(order)).Id);
    }

    [Fact]
    public async Task Finished_order_can_be_created_again()
    {
        var order = await NewOrderAsync(await TopicAsync());
        var first = await CreateAsync(order);
        await MoveAsync(first, OrderState.Done);

        Assert.NotEqual(first.Id, (await CreateAsync(order)).Id);
    }

    [Fact]
    public async Task Claim_works_once()
    {
        var order = await OrderAsync(await TopicAsync());
        var session = Guid.NewGuid();
        await LaterAsync();

        Assert.True(await ClaimAsync(order, session));
        Assert.False(await ClaimAsync(order));

        var claimed = await FreshAsync(order);
        Assert.Equal((OrderState.Running, (Guid?)session), (claimed.State, claimed.SessionId));
        Assert.True(claimed.ChangedAt > order.ChangedAt);
    }

    [Fact]
    public async Task One_of_many_claims_at_once_wins()
    {
        var order = await OrderAsync(await TopicAsync());
        var start = new TaskCompletionSource();
        var claims = Enumerable.Range(0, 20).Select(_ => Task.Run(async () =>
        {
            await start.Task;
            return await ClaimAsync(order);
        }, Ct)).ToList();

        start.SetResult();

        Assert.Single(await Task.WhenAll(claims), won => won);
    }

    [Fact]
    public async Task Claim_from_another_device_fails()
    {
        var order = await OrderAsync(await TopicAsync());

        Assert.False(await Stores.Orders.ClaimAsync(order.Id, OtherDevice, Guid.NewGuid(), Ct));

        Assert.Equal(OrderState.Waiting, (await FreshAsync(order)).State);
    }

    [Fact]
    public async Task Claim_fails_while_the_person_works()
    {
        var topic = await TopicAsync();
        var first = await OrderAsync(topic);
        var second = await CreateAsync(await NewOrderAsync(topic, title: "Kasse", device: OtherDevice));
        await RunningAsync(first);

        Assert.False(await ClaimAsync(second));

        await MoveAsync(first, OrderState.NeedsCeo);
        Assert.True(await ClaimAsync(second));
    }

    [Fact]
    public async Task Claim_fails_while_the_folder_is_used()
    {
        var topic = await TopicAsync();
        var folder = Path.Combine(Path.GetTempPath(), "work", "shop");
        var inFolder = async (string role, string path, Guid device) => await CreateAsync(
            await NewOrderAsync(topic, role, device: device) with { Place = OrderPlace.Folder, Folder = path });
        var first = await inFolder("backend", folder, Device);
        var second = await inFolder("frontend", folder + Path.DirectorySeparatorChar, Device);
        var elsewhere = await inFolder("devops", folder, OtherDevice);
        await RunningAsync(first);
        await MoveAsync(first, OrderState.NeedsCeo);

        Assert.False(await ClaimAsync(second));
        if (OperatingSystem.IsWindows()) Assert.False(await ClaimAsync(await inFolder("tester", folder.ToUpperInvariant(), Device)));
        Assert.True(await ClaimAsync(elsewhere));

        await MoveAsync(first, OrderState.Done);
        Assert.True(await ClaimAsync(second));
    }

    [Fact]
    public async Task Apply_with_a_wrong_state_changes_nothing()
    {
        var topic = await TopicAsync();
        var order = await OrderAsync(topic);
        var change = new OrderChange(OrderState.Done)
        {
            Question = "Weiter?",
            Messages = [new NewMessage(MessageTarget.Topic(topic.Id), MessageSender.System, "Fertig.")],
        };

        Assert.False(await Stores.Orders.ApplyAsync(order.Id, null, OrderState.Running, change, Ct));

        Assert.Equal(order.State, (await FreshAsync(order)).State);
        Assert.Single(await Stores.Messages.ListAsync(topic.Id, Ct));
        Assert.Empty(await OpenQuestionsAsync());
    }

    [Fact]
    public async Task Apply_from_an_old_session_changes_nothing()
    {
        var order = await RunningAsync(await OrderAsync(await TopicAsync()));
        var change = new OrderChange(OrderState.Done);

        Assert.False(await Stores.Orders.ApplyAsync(order.Id, Guid.NewGuid(), OrderState.Running, change, Ct));
        Assert.Equal(OrderState.Running, (await FreshAsync(order)).State);

        Assert.True(await Stores.Orders.ApplyAsync(order.Id, order.SessionId, OrderState.Running, change, Ct));
    }

    [Fact]
    public async Task Apply_writes_state_message_and_question_together()
    {
        var topic = await TopicAsync();
        var order = await RunningAsync(await OrderAsync(topic));

        var changed = await MoveAsync(order, new OrderChange(OrderState.NeedsCeo)
        {
            Question = "Weiter?",
            Branch = "feature/fz-1-warenkorb",
            Reminders = 1,
            Messages = [new NewMessage(MessageTarget.Order(order.Id), MessageSender.System, "Hinweis.")],
        });
        var waiting = await MoveAsync(order, OrderState.Waiting);

        Assert.Equal(OrderState.NeedsCeo, changed.State);
        Assert.Equal(("feature/fz-1-warenkorb", 1), (waiting.Branch, waiting.Reminders));
        Assert.Equal("Hinweis.", Assert.Single(await UndeliveredAsync(MessageTarget.Order(order.Id))).Text);
        Assert.Equal("Weiter?", Assert.Single(await OpenQuestionsAsync()).Text);
    }

    [Fact]
    public async Task Park_reason_and_time_do_not_stay()
    {
        var order = await RunningAsync(await OrderAsync(await TopicAsync()));
        var until = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);

        var parked = await MoveAsync(order, new OrderChange(OrderState.Parked) { ParkReason = ParkReason.Accounts, NotBefore = until });
        var waiting = await MoveAsync(order, OrderState.Waiting);

        Assert.Equal((ParkReason.Accounts, until), (parked.ParkReason, parked.NotBefore));
        Assert.Equal((null, null), (waiting.ParkReason, waiting.NotBefore));

        await MoveAsync(order, new OrderChange(OrderState.Waiting) { ParkReason = ParkReason.Accounts, NotBefore = until });
        var claimed = await RunningAsync(waiting);
        Assert.Equal((null, null), (claimed.ParkReason, claimed.NotBefore));
    }

    [Fact]
    public async Task Message_of_a_change_is_not_newer_than_the_change()
    {
        var order = await RunningAsync(await OrderAsync(await TopicAsync()));

        var parked = await MoveAsync(order, new OrderChange(OrderState.Parked)
        {
            ParkReason = ParkReason.Stuck,
            Messages = [new NewMessage(MessageTarget.Order(order.Id), MessageSender.System, "Hinweis.")],
        });

        Assert.Equal(parked.ChangedAt, Assert.Single(await UndeliveredAsync(MessageTarget.Order(order.Id))).CreatedAt);
    }

    [Fact]
    public async Task Change_stores_every_field()
    {
        var order = await RunningAsync(await OrderAsync(await TopicAsync()));
        var commit = new string('a', 40);
        await MoveAsync(order, new OrderChange(OrderState.Running)
        {
            Branch = "feature/fz-1-warenkorb",
            BaseBranch = "main",
            Commit = commit,
            PullRequest = 7,
            Proof = "Tests gruen.",
            Verdict = ReviewVerdict.Passed,
            Reminders = 1,
            Rounds = 2,
        });

        var kept = await MoveAsync(order, OrderState.Running);

        Assert.Equal(("feature/fz-1-warenkorb", "main", commit, 7),
            (kept.Branch, kept.BaseBranch, kept.Commit, kept.PullRequest));
        Assert.Equal(("Tests gruen.", ReviewVerdict.Passed, 1, 2), (kept.Proof, kept.Verdict, kept.Reminders, kept.Rounds));
        Assert.Equal(order.SessionId, kept.SessionId);
    }

    [Fact]
    public async Task Created_order_is_read_back_whole()
    {
        var topic = await TopicAsync();
        await Stores.Projects.ReplaceAsync(Device, [new ProjectPlace("shop", "https://example.org/acme/shop.git", @"C:\work\shop")], Ct);
        var lead = await OrderAsync(topic, "dev-manager");
        var asked = new NewOrder(topic.Id, lead.Id, OrderKind.Review, OrderPlace.Folder,
            Assert.Single(await Stores.Projects.ListAsync(Ct)).Id, @"C:\work\shop", OtherDevice, (await PersonAsync("tester")).Id,
            lead.PersonId, "Kasse prüfen", "Prüf die Kasse.", "Lass die Tests laufen.")
        {
            Writable = [@"C:\work\docs"],
            Check = ReviewCheck.Logic,
            Commit = new string('c', 40),
        };

        var read = await FreshAsync(await CreateAsync(asked));

        Assert.Equivalent(asked, new NewOrder(read.TopicId, read.ParentId, read.Kind, read.Place, read.ProjectId, read.Folder,
            read.DeviceId, read.PersonId, read.DelegatedBy, read.Title, read.CeoText, read.Brief)
        {
            Writable = read.Writable,
            Check = read.Check,
            Commit = read.Commit,
        }, strict: true);
    }

    [Fact]
    public async Task Apply_may_keep_the_state()
    {
        var order = await RunningAsync(await OrderAsync(await TopicAsync()));
        var change = new OrderChange(OrderState.Running) { Branch = "feature/fz-1-warenkorb" };

        Assert.True(await Stores.Orders.ApplyAsync(order.Id, order.SessionId, OrderState.Running, change, Ct));

        var kept = await FreshAsync(order);
        Assert.Equal((OrderState.Running, order.SessionId, change.Branch), (kept.State, kept.SessionId, kept.Branch));
    }

    [Fact]
    public async Task Failed_apply_leaves_nothing()
    {
        var topic = await TopicAsync();
        var order = await RunningAsync(await OrderAsync(topic));
        var change = new OrderChange(OrderState.NeedsCeo)
        {
            Question = "Weiter?",
            Messages =
            [
                new NewMessage(MessageTarget.Topic(topic.Id), MessageSender.System, "Fertig."),
                new NewMessage(MessageTarget.Order(Guid.NewGuid()), MessageSender.System, "Verirrt."),
            ],
        };

        await Assert.ThrowsAnyAsync<Exception>(
            () => Stores.Orders.ApplyAsync(order.Id, null, OrderState.Running, change, Ct));

        Assert.Equal(OrderState.Running, (await FreshAsync(order)).State);
        Assert.Single(await Stores.Messages.ListAsync(topic.Id, Ct));
        Assert.Empty(await OpenQuestionsAsync());
    }

    [Fact]
    public async Task Unknown_ids_are_refused()
    {
        var topic = await TopicAsync();
        var order = await NewOrderAsync(topic);
        var unknown = Guid.NewGuid();
        Func<Task>[] calls =
        [
            () => SayAsync(MessageTarget.Topic(unknown), sender: MessageSender.System),
            () => SayAsync(MessageTarget.Order(unknown)),
            () => CreateAsync(order with { TopicId = unknown }),
            () => CreateAsync(order with { PersonId = unknown }),
            () => CreateAsync(order with { DelegatedBy = unknown }),
            () => CreateAsync(order with { ProjectId = unknown }),
            () => CreateAsync(order with { ParentId = unknown }),
            () => Stores.Topics.CreateAsync(new NewTopic("Kasse", unknown, Device, CeoText, PlanGate.None), Ct),
            () => Stores.Questions.AskAsync(new NewQuestion(topic.Id, unknown, null, "Weiter?", [], true), Ct),
            () => Stores.Questions.AskAsync(new NewQuestion(unknown, null, null, "Weiter?", [], true), Ct),
            () => Stores.Plans.SaveAsync(unknown, "Plan", "# Schritte", Ct),
        ];

        foreach (var call in calls) await Assert.ThrowsAnyAsync<DbException>(call);

        Assert.Empty(await Stores.Orders.ListAsync(topic.Id, Ct));
        Assert.Empty(await OpenQuestionsAsync());
        Assert.Single(await Stores.Topics.ListAsync(20, Ct));
    }

    [Fact]
    public async Task Orders_come_oldest_first()
    {
        var topic = await TopicAsync();
        var first = await OrderAsync(topic);
        var second = await OrderAsync(topic, "frontend");
        var third = await OrderAsync(topic, "devops");
        Guid[] all = [first.Id, second.Id, third.Id];

        Assert.Equal(all, (await Stores.Orders.ListAsync(topic.Id, Ct)).Select(order => order.Id));
        Assert.Equal(all, (await SnapshotAsync()).Orders.Select(order => order.Id));

        foreach (var order in new[] { third, second, first }) await MoveAsync(order, OrderState.Done);
        Assert.Equal(all, (await Stores.Orders.ListUncheckedAsync(Ct)).Select(order => order.Id));
    }

    [Fact]
    public async Task Cancel_takes_everything_below()
    {
        var topic = await TopicAsync();
        var lead = await OrderAsync(topic, "dev-manager");
        var done = await OrderAsync(topic, "backend", parent: lead.Id);
        var review = await OrderAsync(topic, "tester", parent: done.Id);
        var child = await OrderAsync(topic, "frontend", parent: lead.Id);
        var other = await OrderAsync(topic, "devops");
        await MoveAsync(done, OrderState.Done);
        await SayAsync(MessageTarget.Order(child.Id), "Halt.");
        await AskAsync(child);
        await LaterAsync();

        Assert.True(await Stores.Orders.CancelAsync(lead.Id, Ct));
        Assert.True((await FreshAsync(lead)).ChangedAt > lead.ChangedAt);
        Assert.False(await Stores.Orders.CancelAsync(lead.Id, Ct));
        Assert.False(await Stores.Orders.CancelAsync(done.Id, Ct));

        foreach (var order in new[] { lead, review, child }) Assert.Equal(OrderState.Cancelled, (await FreshAsync(order)).State);
        Assert.Equal(OrderState.Done, (await FreshAsync(done)).State);
        Assert.Equal(OrderState.Waiting, (await FreshAsync(other)).State);
        Assert.Contains(await UndeliveredAsync(MessageTarget.Topic(topic.Id)), message => message.Text.EndsWith("Halt."));
        Assert.Empty(await OpenQuestionsAsync());
    }

    [Theory]
    [MemberData(nameof(Finished))]
    public async Task Finished_order_hands_its_messages_to_the_topic(OrderState state)
    {
        var topic = await TopicAsync();
        await ReadFirstMessageAsync(topic);
        var order = await RunningAsync(await OrderAsync(topic));
        await SayAsync(MessageTarget.Order(order.Id), "Noch etwas.");

        await MoveAsync(order, state);

        Assert.Empty(await UndeliveredAsync(MessageTarget.Order(order.Id)));
        var moved = Assert.Single(await UndeliveredAsync(MessageTarget.Topic(topic.Id)));
        Assert.Matches($@"\b{order.Number}\b", moved.Text.Split('\n')[0]);
        Assert.EndsWith("\nNoch etwas.", moved.Text);
    }

    [Theory]
    [MemberData(nameof(Finished))]
    public async Task Finished_order_closes_its_questions(OrderState state)
    {
        var order = await RunningAsync(await OrderAsync(await TopicAsync()));
        var question = await AskAsync(order);

        await MoveAsync(order, state);

        Assert.Empty(await OpenQuestionsAsync());
        Assert.False(await Stores.Questions.HasBlockingAsync(order.Id, Ct));
        Assert.False(await Stores.Questions.AnswerAsync(question.Number, "Blau", Device, Ct));
    }

    [Fact]
    public async Task Question_of_a_change_is_blocking()
    {
        var order = await RunningAsync(await OrderAsync(await TopicAsync()));

        await MoveAsync(order, new OrderChange(OrderState.NeedsCeo) { Question = "Weiter?" });

        var question = Assert.Single(await OpenQuestionsAsync());
        Assert.Equal((true, order.Id, order.TopicId), (question.Blocking, question.OrderId, question.TopicId));
        Assert.Equal(order.PersonId, question.PersonId);
        Assert.True(await Stores.Questions.HasBlockingAsync(order.Id, Ct));
    }

    [Fact]
    public async Task Message_of_a_change_to_a_finished_order_goes_to_the_topic()
    {
        var topic = await TopicAsync();
        await ReadFirstMessageAsync(topic);
        var order = await RunningAsync(await OrderAsync(topic));

        await MoveAsync(order, new OrderChange(OrderState.Done)
        {
            Messages = [new NewMessage(MessageTarget.Order(order.Id), MessageSender.System, "Fertig.")],
        });

        Assert.Empty(await UndeliveredAsync(MessageTarget.Order(order.Id)));
        Assert.EndsWith("\nFertig.", Assert.Single(await UndeliveredAsync(MessageTarget.Topic(topic.Id))).Text);
    }

    [Fact]
    public async Task Nothing_is_created_below_a_finished_order()
    {
        var topic = await TopicAsync();
        var lead = await OrderAsync(topic, "dev-manager");
        await Stores.Orders.CancelAsync(lead.Id, Ct);

        Assert.Null(await Stores.Orders.CreateAsync(await NewOrderAsync(topic, parent: lead.Id), Ct));

        Assert.Single(await Stores.Orders.ListAsync(topic.Id, Ct));
    }

    [Fact]
    public async Task Involved_lists_everybody_with_a_session()
    {
        var topic = await TopicAsync();
        var order = await OrderAsync(topic);
        var other = await OrderAsync(topic, "devops");
        Assert.Empty(await Stores.Orders.InvolvedAsync(order.Id, Ct));
        var frontend = (await PersonAsync("frontend")).Id;

        await OrderSessionAsync(order, SessionState.Ended);
        await SessionAsync(new SessionOwner(frontend, topic.Id, order.Id), SessionState.Ended);
        await SessionAsync(new SessionOwner(frontend, topic.Id, order.Id), SessionState.Parked);
        await OrderSessionAsync(other);
        await TopicSessionAsync(topic);

        Assert.Equal(new[] { order.PersonId, frontend }.Order(), (await Stores.Orders.InvolvedAsync(order.Id, Ct)).Order());
    }

    [Fact]
    public async Task Order_is_found_by_id_and_number()
    {
        var order = await CreateAsync(await NewOrderAsync(await TopicAsync()) with { Writable = [@"C:\work\shop"] });

        var found = await Stores.Orders.FindAsync(order.Number, Ct);

        Assert.Equal((order.Id, @"C:\work\shop"), (found!.Id, Assert.Single(found.Writable)));
        Assert.Null(await Stores.Orders.FindAsync(Guid.NewGuid(), Ct));
        Assert.Null(await Stores.Orders.FindAsync(order.Number + 1000, Ct));
    }

    [Fact]
    public async Task Unchecked_are_the_done_ones()
    {
        var topic = await TopicAsync();
        var done = await OrderAsync(topic);
        var checkedOff = await OrderAsync(topic, "frontend");
        await OrderAsync(topic, "devops");
        await MoveAsync(done, OrderState.Done);
        await MoveAsync(checkedOff, OrderState.Done);
        await MoveAsync(checkedOff, OrderState.CheckedOff);

        Assert.Equal(done.Id, Assert.Single(await Stores.Orders.ListUncheckedAsync(Ct)).Id);
    }

    [Fact]
    public async Task Reviews_belong_to_their_order()
    {
        var topic = await TopicAsync();
        var order = await OrderAsync(topic);
        var review = await CreateAsync(await NewOrderAsync(topic, "tester", parent: order.Id) with
        {
            Kind = OrderKind.Review,
            Check = ReviewCheck.Runs,
            Commit = new string('a', 40),
        });
        await OrderAsync(topic, "devops", parent: order.Id);
        await MoveAsync(review, OrderState.CheckedOff);

        Assert.Equal(review.Id, Assert.Single(await Stores.Orders.ReviewsAsync(order.Id, Ct)).Id);
    }
}
