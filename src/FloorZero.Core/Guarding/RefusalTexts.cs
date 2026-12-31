namespace FloorZero.Core.Guarding;

// How a refused call begins, the log reads these back
public static class RefusalTexts
{
    public const string Halted = "Angehalten, der CEO muss zustimmen";
    public const string Refused = "Der CEO hat das abgelehnt";

    // The guard program holds its own copy, it references no project
    public const string GuardStopped = "Der Wächter hat den Aufruf angehalten";
}
