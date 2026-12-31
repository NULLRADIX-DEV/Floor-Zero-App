using FloorZero.Core.Sessions;

namespace FloorZero.Tests.Core.Sessions;

public sealed class ResumeRuleTests
{
    private static readonly ResumeFacts Killed = new(
        SessionState.Running, null, WorktreeExists: true, HasClaudeSession: true, TranscriptFound: true, HasPending: false);

    [Theory]
    [InlineData(SessionState.Running)]
    [InlineData(SessionState.Parked)]
    public void Running_and_self_parked_sessions_continue(SessionState state) =>
        Assert.Equal(ResumeAction.Continue, ResumeRule.Decide(Killed with { State = state }).Action);

    [Theory]
    [InlineData(SessionState.Ended)]
    [InlineData(SessionState.Sleeping)]
    public void Other_states_are_skipped(SessionState state) =>
        Assert.Equal(ResumeAction.Skip, ResumeRule.Decide(Killed with { State = state }).Action);

    [Fact]
    public void Held_session_stays_and_says_why()
    {
        var step = ResumeRule.Decide(Killed with { State = SessionState.Parked, HoldReason = "Grund" });

        Assert.Equal(new ResumeStep(ResumeAction.StayHeld, "Grund"), step);
    }

    [Fact]
    public void Missing_worktree_holds_the_session()
    {
        var step = ResumeRule.Decide(Killed with { WorktreeExists = false });

        Assert.Equal(ResumeAction.Hold, step.Action);
        Assert.Contains("Arbeitsordner", step.Reason);
    }

    [Fact]
    public void Order_that_never_arrived_starts_over() =>
        Assert.Equal(
            ResumeAction.StartOver,
            ResumeRule.Decide(Killed with { HasClaudeSession = false, TranscriptFound = false, HasPending = true }).Action);

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void Without_a_transcript_nothing_is_guessed(bool hasClaudeSession, bool hasPending)
    {
        var step = ResumeRule.Decide(Killed with { HasClaudeSession = hasClaudeSession, TranscriptFound = false, HasPending = hasPending });

        Assert.Equal(ResumeAction.Hold, step.Action);
        Assert.Contains("Protokoll", step.Reason);
    }
}
