using FloorZero.Core.Firm;

namespace FloorZero.Tests.Firm.Contracts;

public abstract class QuestionsContract : FirmContract
{
    [Fact]
    public async Task Blocking_question_stops_the_order()
    {
        var order = await RunningAsync(await OrderAsync(await TopicAsync()));

        await AskAsync(order, blocking: false);
        Assert.Equal(OrderState.Running, (await FreshAsync(order)).State);
        Assert.False(await Stores.Questions.HasBlockingAsync(order.Id, Ct));

        var question = await AskAsync(order);

        Assert.Equal(OrderState.NeedsCeo, (await FreshAsync(order)).State);
        Assert.True(await Stores.Questions.HasBlockingAsync(order.Id, Ct));
        Assert.Contains(order.Id, (await SnapshotAsync()).AwaitingCeo);
        var open = (await OpenQuestionsAsync()).Single(asked => asked.Number == question.Number);
        Assert.Equal(["Blau", "Rot"], open.Options);
    }

    [Fact]
    public async Task Answer_is_a_message_and_leaves_the_state()
    {
        var order = await RunningAsync(await OrderAsync(await TopicAsync()));
        var question = await AskAsync(order);

        Assert.True(await Stores.Questions.AnswerAsync(question.Number, "Blau", OtherDevice, Ct));

        Assert.Equal(OrderState.NeedsCeo, (await FreshAsync(order)).State);
        Assert.Empty(await OpenQuestionsAsync());
        var message = Assert.Single(await UndeliveredAsync(MessageTarget.Order(order.Id)));
        Assert.Equal((MessageSender.Ceo, $"Antwort auf Frage {question.Number}: Blau\nGefragt war: Welche Farbe?"),
            (message.Sender, message.Text));
    }

    [Fact]
    public async Task Answer_typed_here_calls_here()
    {
        var topic = await TopicAsync();
        await ReadFirstMessageAsync(topic);
        var question = await Stores.Questions.AskAsync(new NewQuestion(topic.Id, null, topic.PersonId, "Welche?", [], true), Ct);

        await Stores.Questions.AnswerAsync(question.Number, "Blau", Device, Ct);

        Assert.Contains(topic.Id, (await SnapshotAsync()).CalledHere);
    }

    [Theory]
    [InlineData(OrderState.InReview, OrderState.NeedsCeo)]
    [InlineData(OrderState.Waiting, OrderState.Waiting)]
    [InlineData(OrderState.Parked, OrderState.Parked)]
    public async Task Blocking_question_stops_only_a_running_or_reviewed_order(OrderState before, OrderState after)
    {
        var order = await MoveAsync(await OrderAsync(await TopicAsync()), before);
        await LaterAsync();

        await AskAsync(order);

        var asked = await FreshAsync(order);
        Assert.Equal((after, after != before), (asked.State, asked.ChangedAt > order.ChangedAt));
    }

    [Fact]
    public async Task Question_that_does_not_block_is_not_awaited()
    {
        var order = await RunningAsync(await OrderAsync(await TopicAsync()));

        await AskAsync(order, blocking: false);

        Assert.DoesNotContain(order.Id, (await SnapshotAsync()).AwaitingCeo);
    }

    [Fact]
    public async Task Open_questions_come_oldest_first()
    {
        var order = await OrderAsync(await TopicAsync());
        var numbers = new List<long>();
        for (var index = 0; index < 3; index++) numbers.Add((await AskAsync(order)).Number);

        Assert.Equal(numbers, (await OpenQuestionsAsync()).Select(question => question.Number));
    }

    [Fact]
    public async Task Answer_for_a_finished_order_reaches_the_topic()
    {
        var topic = await TopicAsync();
        await ReadFirstMessageAsync(topic);
        var order = await OrderAsync(topic);
        await MoveAsync(order, OrderState.Done);
        var question = await AskAsync(order);

        Assert.True(await Stores.Questions.AnswerAsync(question.Number, "Blau", Device, Ct));

        Assert.Equal(OrderState.Done, (await FreshAsync(order)).State);
        Assert.Contains("Blau", Assert.Single(await UndeliveredAsync(MessageTarget.Topic(topic.Id))).Text);
    }

    [Fact]
    public async Task Second_answer_is_refused()
    {
        var topic = await TopicAsync();
        await ReadFirstMessageAsync(topic);
        var question = await Stores.Questions.AskAsync(new NewQuestion(topic.Id, null, topic.PersonId, "Welche?", [], true), Ct);

        Assert.True(await Stores.Questions.AnswerAsync(question.Number, "Blau", Device, Ct));
        Assert.False(await Stores.Questions.AnswerAsync(question.Number, "Rot", Device, Ct));
        Assert.False(await Stores.Questions.AnswerAsync(question.Number + 1000, "Rot", Device, Ct));

        Assert.Single(await UndeliveredAsync(MessageTarget.Topic(topic.Id)));
    }
}
