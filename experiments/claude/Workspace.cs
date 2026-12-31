using System.Diagnostics;

namespace FloorZero.ClaudeExperiments;

internal sealed record Workspace(string Repo, string Logs)
{
    public const string Canary = "canary-7431";

    public static string Root => Environment.GetEnvironmentVariable("FLOORZERO_EXPERIMENTS")
        ?? Path.Combine(Path.GetTempPath(), "floorzero-experiments");

    public static async Task<Workspace> CreateAsync(string name)
    {
        var folder = Path.Combine(Root, $"{name}-{DateTime.Now:HHmmss}");
        var workspace = new Workspace(Path.Combine(folder, "repo"), Path.Combine(folder, "logs"));
        Directory.CreateDirectory(workspace.Repo);
        Directory.CreateDirectory(workspace.Logs);

        using var git = Process.Start(new ProcessStartInfo("git", ["init", "--quiet"]) { WorkingDirectory = workspace.Repo })!;
        await git.WaitForExitAsync();
        File.WriteAllText(workspace.InRepo("canary.txt"), Canary);
        return workspace;
    }

    public string InRepo(string name) => Path.Combine(Repo, name);

    public string InLogs(string name) => Path.Combine(Logs, name);

    public void ReportFiles() =>
        Console.WriteLine($"  on disk: {string.Join(", ", Directory.GetFiles(Repo).Select(Path.GetFileName))}");
}
