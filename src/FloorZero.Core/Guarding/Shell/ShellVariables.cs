namespace FloorZero.Core.Guarding;

public static class ShellVariables
{
    public static string? Home()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return home.Length == 0 ? null : home;
    }

    public static string? Value(string name) => name switch
    {
        "HOME" => Home(),
        "TMPDIR" or "TEMP" or "TMP" => Path.GetTempPath().TrimEnd('\\', '/'),
        _ => null,
    };
}
