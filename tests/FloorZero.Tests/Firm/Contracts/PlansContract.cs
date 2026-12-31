using FloorZero.Core.Firm;

namespace FloorZero.Tests.Firm.Contracts;

public abstract class PlansContract : FirmContract
{
    private Task<Plan> SaveAsync(Topic topic) => Stores.Plans.SaveAsync(topic.Id, "Plan", "# Schritte", Ct);

    private Task<bool> DecideAsync(Topic topic, int version, bool approved, string? words = null) =>
        Stores.Plans.DecideAsync(topic.Id, version, approved, words, Device, Ct);

    [Fact]
    public async Task Required_plan_closes_the_gate()
    {
        var topic = await TopicAsync();

        await Stores.Plans.RequireAsync(topic.Id, Ct);

        Assert.Equal(PlanGate.Required, (await FreshAsync(topic)).Plan);
    }

    [Fact]
    public async Task New_version_needs_a_new_approval()
    {
        var topic = await TopicAsync();
        var first = await SaveAsync(topic);
        Assert.Equal(PlanGate.Required, (await FreshAsync(topic)).Plan);
        await DecideAsync(topic, first.Version, approved: true);

        var second = await SaveAsync(topic);

        Assert.Equal((1, 2), (first.Version, second.Version));
        Assert.Equal(PlanGate.Required, (await FreshAsync(topic)).Plan);
        Assert.Null((await Stores.Plans.FindLatestAsync(topic.Id, Ct))!.Approved);
    }

    [Fact]
    public async Task Old_version_cannot_be_approved()
    {
        var topic = await TopicAsync();
        await ReadFirstMessageAsync(topic);
        await SaveAsync(topic);
        await SaveAsync(topic);

        Assert.False(await DecideAsync(topic, 1, approved: true));

        Assert.Equal(PlanGate.Required, (await FreshAsync(topic)).Plan);
        Assert.Empty(await UndeliveredAsync(MessageTarget.Topic(topic.Id)));
    }

    [Fact]
    public async Task Approval_opens_the_gate_and_tells_the_topic()
    {
        var topic = await TopicAsync();
        await ReadFirstMessageAsync(topic);
        await SaveAsync(topic);
        await Stores.Topics.HoldAsync(topic.Id, "Budget erreicht.", Ct);

        Assert.True(await DecideAsync(topic, 1, approved: true, "Los geht's."));
        Assert.False(await DecideAsync(topic, 1, approved: false));

        var approved = await FreshAsync(topic);
        Assert.Equal((PlanGate.Approved, false), (approved.Plan, approved.Held));
        var message = Assert.Single(await UndeliveredAsync(MessageTarget.Topic(topic.Id)));
        Assert.Equal((MessageSender.Ceo, true), (message.Sender, message.Text.Contains("Los geht's.")));
        Assert.Contains(topic.Id, (await SnapshotAsync()).CalledHere);

        await Stores.Plans.RequireAsync(topic.Id, Ct);
        Assert.Equal(PlanGate.Required, (await FreshAsync(topic)).Plan);
    }

    [Fact]
    public async Task Long_plan_comes_back_whole()
    {
        var topic = await TopicAsync();
        var steps = string.Concat(Enumerable.Range(1, 8000).Select(step => $"{step}. Warenkorb bauen.\n"));
        var markdown = steps + "Ende.";
        Assert.True(markdown.Length > 150_000);

        var saved = await Stores.Plans.SaveAsync(topic.Id, "Plan", markdown, Ct);

        Assert.Equal(markdown, saved.Markdown);
        Assert.Equal(markdown, (await Stores.Plans.FindLatestAsync(topic.Id, Ct))!.Markdown);
    }

    [Fact]
    public async Task Refusal_keeps_the_gate_closed()
    {
        var topic = await TopicAsync();
        await ReadFirstMessageAsync(topic);
        await SaveAsync(topic);

        Assert.True(await DecideAsync(topic, 1, approved: false, "Zu teuer."));

        Assert.Equal(PlanGate.Required, (await FreshAsync(topic)).Plan);
        Assert.Contains("Zu teuer.", Assert.Single(await UndeliveredAsync(MessageTarget.Topic(topic.Id))).Text);
    }

    [Fact]
    public async Task Plan_knows_its_decision()
    {
        var topic = await TopicAsync();
        Assert.Null(await Stores.Plans.FindLatestAsync(topic.Id, Ct));
        await SaveAsync(topic);
        var open = await Stores.Plans.FindLatestAsync(topic.Id, Ct);
        Assert.Equal(("Plan", "# Schritte", (bool?)null), (open!.Title, open.Markdown, open.Approved));

        await DecideAsync(topic, 1, approved: false);
        Assert.False((await Stores.Plans.FindLatestAsync(topic.Id, Ct))!.Approved);

        await SaveAsync(topic);
        await DecideAsync(topic, 2, approved: true);
        Assert.True((await Stores.Plans.FindLatestAsync(topic.Id, Ct))!.Approved);
    }
}
