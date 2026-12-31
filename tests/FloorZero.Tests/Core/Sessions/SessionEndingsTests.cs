using FloorZero.Core.Sessions;

namespace FloorZero.Tests.Core.Sessions;

public sealed class SessionEndingsTests
{
    [Theory]
    [InlineData(SessionEnding.Finished, SessionState.Ended, 0)]
    [InlineData(SessionEnding.Failed, SessionState.Parked, 1)]
    [InlineData(SessionEnding.Waiting, SessionState.Parked, 3)]
    [InlineData(SessionEnding.Interrupted, SessionState.Parked, 3)]
    [InlineData(SessionEnding.Broken, SessionState.Parked, 1)]
    [InlineData(SessionEnding.Held, SessionState.Parked, 3)]
    [InlineData(SessionEnding.AwaitingCeo, SessionState.Parked, 3)]
    public void Ending_gives_state_and_exit_code(SessionEnding ending, SessionState state, int exitCode)
    {
        Assert.Equal(state, SessionEndings.StateAfter(ending));
        Assert.Equal(exitCode, SessionEndings.ExitCode(ending));
    }
}
