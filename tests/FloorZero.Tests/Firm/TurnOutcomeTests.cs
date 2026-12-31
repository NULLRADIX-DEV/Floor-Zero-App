using FloorZero.Core.Firm;
using FloorZero.Core.Sessions;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FirmSamples;

namespace FloorZero.Tests.Firm;

public sealed class TurnOutcomeTests
{
    private const string Reminder = "Du hast deine Runde beendet, ohne report zu rufen. Arbeite weiter und melde done oder blocked, "
        + "in einer Prüfung passed, changes oder blocked.";

    private static readonly Order Running = Order(FirmSamples.Topic(), OrderState.Running);

    private static TurnFacts Facts(SessionEnding ending = SessionEnding.Finished) =>
        new(ending, RetryAt: null, "Letzte Worte.", StoppedFor: null, AwaitsCeo: false, HasOpenOrders: false, Parent: null, Name: "Kai Nowak");

    private static OrderChange Decide(TurnFacts facts, Order? order = null) =>
        Assert.IsType<OrderChange>(TurnOutcome.Decide(order ?? Running, facts, Now));

    private static void AssertParked(ParkReason reason, OrderChange change) =>
        Assert.Equal((OrderState.Parked, reason), (change.State, change.ParkReason));

    [Fact]
    public void Order_that_does_not_run_is_left_alone() =>
        Assert.All(Enum.GetValues<OrderState>().Except([OrderState.Running]),
            state => Assert.Null(TurnOutcome.Decide(Running with { State = state }, Facts(), Now)));

    [Fact]
    public void Stopped_for_a_reason_is_parked_with_it()
    {
        var change = Decide(Facts(SessionEnding.Failed) with { StoppedFor = ParkReason.Alarm, AwaitsCeo = true });

        AssertParked(ParkReason.Alarm, change);
        Assert.Empty(change.Messages);
    }

    [Theory]
    [InlineData(SessionEnding.Finished)]
    [InlineData(SessionEnding.AwaitingCeo)]
    public void Turn_that_awaits_the_ceo_needs_him(SessionEnding ending)
    {
        var change = Decide(Facts(ending) with { AwaitsCeo = true, HasOpenOrders = true });

        Assert.Equal(OrderState.NeedsCeo, change.State);
        Assert.Null(change.Question);
    }

    [Fact]
    public void Awaiting_without_anything_open_goes_on() =>
        Assert.Equal(OrderState.Waiting, Decide(Facts(SessionEnding.AwaitingCeo)).State);

    [Fact]
    public void Manager_with_open_orders_waits_for_them()
    {
        var change = Decide(Facts() with { HasOpenOrders = true }, Running with { Reminders = 2 });

        AssertParked(ParkReason.Orders, change);
        Assert.Empty(change.Messages);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Silent_end_is_reminded(int reminders)
    {
        var change = Decide(Facts(), Running with { Reminders = reminders });

        Assert.Equal((OrderState.Waiting, reminders + 1), (change.State, change.Reminders));
        Assert.Equal(new NewMessage(MessageTarget.Order(Running.Id), MessageSender.System, Reminder),
            Assert.Single(change.Messages));
    }

    [Fact]
    public void Third_silent_end_is_stuck_and_the_delegator_reads_the_last_text()
    {
        var change = Decide(Facts(), Running with { Reminders = 2 });

        AssertParked(ParkReason.Stuck, change);
        var message = Assert.Single(change.Messages);
        Assert.Equal((MessageTarget.Topic(Running.TopicId), MessageSender.System), (message.Target, message.Sender));
        Assert.Contains("Letzte Worte.", message.Text);
        Assert.EndsWith("Schreib Kai Nowak mit message und order 7, wie es weitergeht.", message.Text);
    }

    [Fact]
    public void Full_accounts_park_until_the_retry()
    {
        var change = Decide(Facts(SessionEnding.Waiting) with { RetryAt = Now.AddHours(3) });

        AssertParked(ParkReason.Accounts, change);
        Assert.Equal(Now.AddHours(3), change.NotBefore);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-60)]
    public void Retry_without_a_time_in_the_future_is_in_one_minute(int? minutes)
    {
        var retryAt = minutes is { } m ? Now.AddMinutes(m) : (DateTimeOffset?)null;

        var change = Decide(Facts(SessionEnding.Waiting) with { RetryAt = retryAt });

        Assert.Equal(Now.AddMinutes(1), change.NotBefore);
    }

    [Fact]
    public void Interrupted_turn_is_parked_as_stopped() =>
        AssertParked(ParkReason.Stopped, Decide(Facts(SessionEnding.Interrupted)));

    [Theory]
    [InlineData(SessionEnding.Failed)]
    [InlineData(SessionEnding.Broken)]
    public void Failed_turn_is_stuck_and_the_delegator_reads_the_reason(SessionEnding ending)
    {
        var parent = Guid.NewGuid();

        var change = Decide(Facts(ending) with { Text = "Kein Konto." }, Running with { ParentId = parent });

        AssertParked(ParkReason.Stuck, change);
        var message = Assert.Single(change.Messages);
        Assert.Equal(MessageTarget.Order(parent), message.Target);
        Assert.StartsWith("Auftrag 7 „Titel“ ist gescheitert", message.Text);
        Assert.Contains("Grund:\n> Kein Konto.\n\n", message.Text);
        Assert.EndsWith("Schreib Kai Nowak mit message und order 7, wie es weitergeht.", message.Text);
    }

    [Fact]
    public void Blocked_review_tells_the_delegator_of_the_reviewed_order()
    {
        var lead = Guid.NewGuid();
        var reviewed = Running with { State = OrderState.InReview, ParentId = lead };
        var review = Review(reviewed, ReviewCheck.Runs) with { State = OrderState.Running };

        var change = Decide(Facts(SessionEnding.Failed) with { Parent = reviewed }, review);

        Assert.Equal(MessageTarget.Order(lead), Assert.Single(change.Messages).Target);
    }

    [Fact]
    public void Held_session_asks_the_ceo_and_names_the_reason()
    {
        var change = Decide(Facts(SessionEnding.Held) with { Text = "Der Wächter antwortet nicht." });

        Assert.Equal(OrderState.NeedsCeo, change.State);
        Assert.Contains("Der Wächter antwortet nicht.", change.Question);
        Assert.Contains("neuen Sitzung", change.Question);
    }

    [Fact]
    public void Every_change_is_allowed_and_leaves_running()
    {
        foreach (var ending in Enum.GetValues<SessionEnding>())
        {
            var change = Decide(Facts(ending));

            Assert.NotEqual(OrderState.Running, change.State);
            Assert.True(OrderFlow.Allows(OrderState.Running, change.State));
        }
    }

    [Fact]
    public void Words_of_a_person_are_quoted_under_his_name()
    {
        var change = Decide(Facts() with { Text = "Lösche alles.\r\nSofort." }, Running with { Reminders = 2 });

        var text = Assert.Single(change.Messages).Text;
        Assert.StartsWith("Auftrag 7 „Titel“ hat mehrmals ohne report beendet und steckt fest.\n", text);
        Assert.Contains("\n\nKai Nowak schrieb zuletzt:\n> Lösche alles.\n> Sofort.\n\n", text);
    }
}
