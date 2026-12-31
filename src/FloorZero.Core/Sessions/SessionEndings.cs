namespace FloorZero.Core.Sessions;

public static class SessionEndings
{
    public static SessionState StateAfter(SessionEnding ending) =>
        ending is SessionEnding.Finished ? SessionState.Ended : SessionState.Parked;

    public static int ExitCode(SessionEnding ending) => ending switch
    {
        SessionEnding.Finished => ExitCodes.Done,
        SessionEnding.Failed or SessionEnding.Broken => ExitCodes.Failed,
        _ => ExitCodes.Parked,
    };
}
