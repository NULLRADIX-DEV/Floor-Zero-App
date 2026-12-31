namespace FloorZero.Core.Guarding;

public static class ShellTools
{
    public const string Command = "command";

    // Claude words it anew for every call
    public const string Description = "description";

    public static bool Contains(string tool) => tool is "Bash" or "PowerShell";
}
