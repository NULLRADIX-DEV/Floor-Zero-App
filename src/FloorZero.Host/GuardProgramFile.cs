namespace FloorZero.Host;

// The programs the guard needs beside the host
public static class GuardProgramFile
{
    public static string Find() => Find(AppContext.BaseDirectory);

    public static string Find(string hostFolder) => Beside(hostFolder, "FloorZero.Guard", "Der Wächter");

    public static string FindReader() => FindReader(AppContext.BaseDirectory);

    public static string FindReader(string hostFolder) => Beside(hostFolder, "FloorZero.PowerShell", "Das Leseprogramm des Wächters");

    // Never through the PATH: another program could answer for the guard
    private static string Beside(string hostFolder, string program, string what)
    {
        var name = OperatingSystem.IsWindows() ? program + ".exe" : program;
        var path = Path.Combine(Path.GetFullPath(hostFolder), name);
        return File.Exists(path)
            ? path
            : throw new HostException($"{what} {name} fehlt neben dem Programm ({path}). Bitte Floor Zero neu bauen.");
    }
}
