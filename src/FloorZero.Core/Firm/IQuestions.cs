namespace FloorZero.Core.Firm;

public interface IQuestions
{
    // A blocking one puts a running or reviewed order on needs ceo
    Task<Question> AskAsync(NewQuestion question, CancellationToken ct);

    // Also writes the message of the CEO, the order keeps its state. False when nothing is open
    Task<bool> AnswerAsync(long number, string answer, Guid deviceId, CancellationToken ct);

    Task<IReadOnlyList<Question>> ListOpenAsync(CancellationToken ct);

    Task<bool> HasBlockingAsync(Guid orderId, CancellationToken ct);
}
