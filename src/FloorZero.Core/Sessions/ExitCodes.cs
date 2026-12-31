namespace FloorZero.Core.Sessions;

public static class ExitCodes
{
    public const int Done = 0;
    public const int Failed = 1;
    public const int Parked = 3;

    // Of several sessions: an error counts most, then a parked one
    public static int Worse(int first, int second) => first == Failed || second == Done ? first : second;
}
