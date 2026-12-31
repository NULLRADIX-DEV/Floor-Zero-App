namespace FloorZero.Tests.Support;

public static class FakeClaude
{
    public static string Path { get; } = BuiltProgram.Path("FloorZero.FakeClaude");

    // A copy under another name, to see whether something starts it from the PATH
    public static string CopyAs(string folder, string name)
    {
        foreach (var suffix in new[] { ".dll", ".runtimeconfig.json", ".deps.json" })
        {
            var file = "FloorZero.FakeClaude" + suffix;
            File.Copy(System.IO.Path.Combine(AppContext.BaseDirectory, file), System.IO.Path.Combine(folder, file));
        }

        var copy = System.IO.Path.Combine(folder, OperatingSystem.IsWindows() ? name + ".exe" : name);
        File.Copy(Path, copy);
        return copy;
    }
}
