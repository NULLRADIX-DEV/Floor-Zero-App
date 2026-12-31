using System.Text;
using FloorZero.Core.Firm;
using FloorZero.Core.Text;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Firm.Contracts;

public abstract class MessagesContract : FirmContract
{
    [Fact]
    public async Task Undelivered_come_in_order()
    {
        var order = await OrderAsync(await TopicAsync());
        var target = MessageTarget.Order(order.Id);
        foreach (var text in new[] { "eins", "zwei", "drei" }) await SayAsync(target, text);

        var messages = await UndeliveredAsync(target);

        Assert.Equal(["eins", "zwei", "drei"], messages.Select(message => message.Text));
        Assert.Equal(messages.Select(message => message.Number).Order(), messages.Select(message => message.Number));
        Assert.Distinct(messages.Select(message => message.Number));
    }

    [Fact]
    public async Task Delivered_message_does_not_come_again()
    {
        var order = await RunningAsync(await OrderAsync(await TopicAsync()));
        var target = MessageTarget.Order(order.Id);
        var first = await SayAsync(target, "eins");
        await SayAsync(target, "zwei");

        await Stores.Messages.MarkDeliveredAsync([first.Id], order.SessionId!.Value, Ct);

        Assert.Equal("zwei", Assert.Single(await UndeliveredAsync(target)).Text);
        var listed = await Stores.Messages.ListAsync(order.TopicId, Ct);
        Assert.NotNull(listed.Single(message => message.Id == first.Id).DeliveredAt);
    }

    [Fact]
    public async Task Old_session_cannot_mark_delivered()
    {
        var topic = await TopicAsync();
        var order = await RunningAsync(await OrderAsync(topic));
        var toOrder = await SayAsync(MessageTarget.Order(order.Id));
        var old = Guid.NewGuid();
        var current = Guid.NewGuid();
        await Stores.Topics.AttachSessionAsync(topic.Id, Device, null, old, Ct);
        await Stores.Topics.AttachSessionAsync(topic.Id, Device, old, current, Ct);
        var toTopic = (await UndeliveredAsync(MessageTarget.Topic(topic.Id))).Single();

        await Stores.Messages.MarkDeliveredAsync([toOrder.Id, toTopic.Id], old, Ct);

        Assert.Single(await UndeliveredAsync(MessageTarget.Order(order.Id)));
        Assert.Single(await UndeliveredAsync(MessageTarget.Topic(topic.Id)));
    }

    [Fact]
    public async Task Message_for_the_ceo_is_no_mail()
    {
        var topic = await TopicAsync();
        await ReadFirstMessageAsync(topic);

        await Stores.Messages.AddAsync(
            new NewMessage(MessageTarget.Topic(topic.Id), MessageSender.Person, "Antwort.") { ForCeo = true, PersonId = topic.PersonId }, Ct);

        Assert.Empty(await UndeliveredAsync(MessageTarget.Topic(topic.Id)));
        var listed = (await Stores.Messages.ListAsync(topic.Id, Ct))[^1];
        Assert.Equal(("Antwort.", true, topic.PersonId), (listed.Text, listed.ForCeo, listed.PersonId));
    }

    [Fact]
    public async Task Message_to_a_finished_order_goes_to_the_topic()
    {
        var topic = await TopicAsync();
        var order = await OrderAsync(topic);
        await MoveAsync(order, OrderState.Done);

        var message = await SayAsync(MessageTarget.Order(order.Id), "Noch etwas.");

        Assert.Equal(MessageTarget.Topic(topic.Id), message.Target);
        Assert.Matches($@"\b{order.Number}\b", message.Text.Split('\n')[0]);
        Assert.EndsWith("\nNoch etwas.", message.Text);
        Assert.Empty(await UndeliveredAsync(MessageTarget.Order(order.Id)));
    }

    [Fact]
    public async Task Second_delivery_keeps_the_first_time()
    {
        var order = await RunningAsync(await OrderAsync(await TopicAsync()));
        var sent = await SayAsync(MessageTarget.Order(order.Id));
        var delivered = async () =>
            (await Stores.Messages.ListAsync(order.TopicId, Ct)).Single(message => message.Id == sent.Id).DeliveredAt;
        await Stores.Messages.MarkDeliveredAsync([sent.Id], order.SessionId!.Value, Ct);
        var first = await delivered();
        await LaterAsync();

        await Stores.Messages.MarkDeliveredAsync([sent.Id], order.SessionId!.Value, Ct);

        Assert.Equal(first, await delivered());
    }

    [Fact]
    public async Task Secret_in_a_text_is_removed()
    {
        var secret = TestSecret.GitHubToken();
        var text = $"Nimm {secret} dafür.";
        var cto = await PersonAsync("cto");
        var topic = await Stores.Topics.CreateAsync(new NewTopic(text, cto.Id, Device, text, PlanGate.Required), Ct);
        var asked = await NewOrderAsync(topic) with { Title = text, CeoText = text, Brief = text };
        var order = await RunningAsync(await CreateAsync(asked));
        var again = await CreateAsync(asked);
        var changed = await MoveAsync(order, new OrderChange(OrderState.Running) { Proof = text, Question = text });
        await Stores.Questions.AskAsync(new NewQuestion(topic.Id, null, cto.Id, text, [text], false), Ct);
        await SayAsync(MessageTarget.Order(order.Id), text);
        await Stores.Topics.HoldAsync(topic.Id, text, Ct);
        await Stores.Plans.SaveAsync(topic.Id, text, text, Ct);
        await Stores.Plans.DecideAsync(topic.Id, 1, false, text, Device, Ct);
        var plan = (await Stores.Plans.FindLatestAsync(topic.Id, Ct))!;

        Assert.Equal(order.Id, again.Id);
        string[] stored =
        [
            topic.Title, changed.Title, changed.CeoText, changed.Brief, changed.Proof!, plan.Title, plan.Markdown,
            .. (await OpenQuestionsAsync()).SelectMany(question => new[] { question.Text }.Concat(question.Options)),
            .. (await Stores.Messages.ListAsync(topic.Id, Ct)).Select(message => message.Text),
        ];
        Assert.All(stored, value =>
        {
            Assert.DoesNotContain(secret, value);
            Assert.Contains("[entfernt]", value);
        });
    }

    [Fact]
    public async Task Long_text_is_cut()
    {
        var topic = await TopicAsync();

        var message = await SayAsync(MessageTarget.Topic(topic.Id), new string('.', 70_000));

        Assert.InRange(Encoding.UTF8.GetByteCount(message.Text), 1, EventText.MaxBytes);
        Assert.Equal(message.Text, (await Stores.Messages.ListAsync(topic.Id, Ct))[^1].Text);
    }

    [Fact]
    public async Task Same_id_twice_is_one_message()
    {
        var topic = await TopicAsync();
        var message = new NewMessage(MessageTarget.Topic(topic.Id), MessageSender.Ceo, "Weiter.") { Id = Guid.NewGuid() };

        var first = await Stores.Messages.AddAsync(message, Ct);
        var second = await Stores.Messages.AddAsync(message, Ct);

        Assert.Equal((message.Id, first.Number), (second.Id, second.Number));
        Assert.Equal(2, (await Stores.Messages.ListAsync(topic.Id, Ct)).Count);
    }

    [Fact]
    public async Task Same_id_twice_is_one_topic()
    {
        var topic = new NewTopic("Warenkorb", (await PersonAsync("cto")).Id, Device, CeoText, PlanGate.None) { Id = Guid.NewGuid() };

        var first = await Stores.Topics.CreateAsync(topic, Ct);
        var second = await Stores.Topics.CreateAsync(topic, Ct);

        Assert.Equal((topic.Id, first.Number), (second.Id, second.Number));
        Assert.Single(await Stores.Messages.ListAsync(first.Id, Ct));
    }

    [Fact]
    public async Task List_holds_the_messages_of_the_orders()
    {
        var topic = await TopicAsync();
        var order = await RunningAsync(await OrderAsync(topic));
        var toOrder = await SayAsync(MessageTarget.Order(order.Id), "an den Auftrag");
        await Stores.Messages.MarkDeliveredAsync([toOrder.Id], order.SessionId!.Value, Ct);
        await SayAsync(MessageTarget.Topic(topic.Id), "an das Thema");
        await SayAsync(MessageTarget.Order((await OrderAsync(await TopicAsync(), "frontend")).Id), "anderes Thema");

        var texts = (await Stores.Messages.ListAsync(topic.Id, Ct)).Select(message => message.Text);

        Assert.Equal([CeoText, "an den Auftrag", "an das Thema"], texts);
    }
}
