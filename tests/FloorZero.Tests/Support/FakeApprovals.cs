using FloorZero.Core.Guarding;

namespace FloorZero.Tests.Support;

public sealed record AskedApproval(Guid Session, string CallHash, string Summary, IReadOnlyList<StandingKind> Kinds);

public sealed class FakeApprovals : IApprovals
{
    private readonly Dictionary<string, ApprovalAnswer> _answers = [];
    private readonly List<AskedApproval> _asked = [];

    public IReadOnlyList<AskedApproval> Asked
    {
        get
        {
            lock (_answers) return [.. _asked];
        }
    }

    public void Grant() => Answer(ApprovalAnswer.Granted);

    public void Refuse() => Answer(ApprovalAnswer.Refused);

    public Task<ApprovalAnswer> AskAsync(Guid sessionId, string callHash, string summary, IReadOnlyList<StandingKind> kinds, CancellationToken ct)
    {
        lock (_answers)
        {
            _asked.Add(new AskedApproval(sessionId, callHash, summary, kinds));
            var answer = _answers.GetValueOrDefault(callHash, ApprovalAnswer.Open);
            if (answer == ApprovalAnswer.Granted) _answers.Remove(callHash);
            return Task.FromResult(answer);
        }
    }

    private void Answer(ApprovalAnswer answer)
    {
        lock (_answers) _answers[_asked[^1].CallHash] = answer;
    }
}
