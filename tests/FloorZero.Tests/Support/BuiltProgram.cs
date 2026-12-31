namespace FloorZero.Tests.Support;

public static class BuiltProgram
{
    public static string Path(string name) => System.IO.Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? $"{name}.exe" : name);
}
