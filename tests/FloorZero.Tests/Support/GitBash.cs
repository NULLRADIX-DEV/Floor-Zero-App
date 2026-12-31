using System.Diagnostics;
using System.Text;

namespace FloorZero.Tests.Support;

public static class GitBash
{
    public static ProcessStartInfo Command(string command, string folder)
    {
        var info = new ProcessStartInfo(Path())
        {
            WorkingDirectory = folder,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        info.ArgumentList.Add("-c");
        info.ArgumentList.Add(command);
        return info;
    }

    // A plain "bash" on Windows can be the one of WSL
    private static string Path()
    {
        if (!OperatingSystem.IsWindows()) return "/bin/bash";
        var git = System.Environment.GetEnvironmentVariable("PATH")!.Split(';')
            .Select(folder => System.IO.Path.Combine(folder, "git.exe"))
            .First(File.Exists);
        for (var folder = Directory.GetParent(git); folder is not null; folder = folder.Parent)
        {
            var bash = System.IO.Path.Combine(folder.FullName, "bin", "bash.exe");
            if (File.Exists(bash)) return bash;
        }

        throw new FileNotFoundException("Git Bash was not found next to git.");
    }
}
