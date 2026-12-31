using FloorZero.Core.Firm;

namespace FloorZero.Tests.Support;

internal sealed class FakeQuestions(FakeFirm firm) : IQuestions
{
    public Task<Question> AskAsync(NewQuestion question, CancellationToken ct) => firm.CallAsync((memory, now) =>
    {
        var asked = memory.Ask(question, now);
        if (question.Blocking && question.OrderId is { } id
            && memory.Orders[id] is { State: OrderState.Running or OrderState.InReview } order)
            memory.Orders[id] = order with { State = OrderState.NeedsCeo, ChangedAt = now };
        return asked;
    }, ct);

    public Task<bool> AnswerAsync(long number, string answer, Guid deviceId, CancellationToken ct) => firm.CallAsync((memory, now) =>
    {
        if (memory.OpenQuestions.Find(open => open.Number == number) is not { } question) return false;

        memory.OpenQuestions.Remove(question);
        var target = question.OrderId is { } order ? MessageTarget.Order(order) : MessageTarget.Topic(question.TopicId);
        var text = $"Antwort auf Frage {number}: {answer}\nGefragt war: {question.Text}";
        memory.Write(new NewMessage(target, MessageSender.Ceo, text) { DeviceId = deviceId }, now);
        return true;
    }, ct);

    public Task<IReadOnlyList<Question>> ListOpenAsync(CancellationToken ct) =>
        firm.CallAsync<IReadOnlyList<Question>>((memory, _) => [.. memory.OpenQuestions], ct);

    public Task<bool> HasBlockingAsync(Guid orderId, CancellationToken ct) =>
        firm.CallAsync((memory, _) => memory.OpenQuestions.Exists(open => open.Blocking && open.OrderId == orderId), ct);
}
