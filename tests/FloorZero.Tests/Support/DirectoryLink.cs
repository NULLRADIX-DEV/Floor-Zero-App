using System.Diagnostics;

namespace FloorZero.Tests.Support;

public static class DirectoryLink
{
    public static void Create(string link, string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }

        var info = new ProcessStartInfo("cmd") { CreateNoWindow = true };
        info.ArgumentList.Add("/c");
        info.ArgumentList.Add("mklink");
        info.ArgumentList.Add("/J");
        info.ArgumentList.Add(link);
        info.ArgumentList.Add(target);
        using var process = Process.Start(info)!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    public static void Remove(string link)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.Delete(link);
            return;
        }

        File.Delete(link);
    }
}
