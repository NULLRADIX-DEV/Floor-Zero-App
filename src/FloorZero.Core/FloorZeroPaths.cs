namespace FloorZero.Core;

public static class FloorZeroPaths
{
    public static string Home =>
        Environment.GetEnvironmentVariable("FLOORZERO_HOME") is { Length: > 0 } home
            ? Path.GetFullPath(home)
            : Path.Combine(LocalAppData, "FloorZero");

    public static string Worktrees => Path.Combine(Home, "Worktrees");

    public static string Outbox => Path.Combine(Home, "Outbox");

    public static string Accounts => Path.Combine(Home, "Accounts");

    public static string Sessions => Path.Combine(Home, "Sessions");

    // DoNotVerify: Linux returns an empty string for a missing folder
    private static string LocalAppData => Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
}
