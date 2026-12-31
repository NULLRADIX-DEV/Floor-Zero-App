namespace FloorZero.Tests.Support;

public static class PowerShellProgram
{
    public static string Path { get; } = Beside("FloorZero.PowerShell");

    public static string Fake { get; } = Beside("FloorZero.FakeReader");

    private static string Beside(string name) =>
        System.IO.Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? name + ".exe" : name);
}
