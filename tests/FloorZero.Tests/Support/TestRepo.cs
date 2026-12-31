using FloorZero.Engine;

namespace FloorZero.Tests.Support;

public static class TestRepo
{
    public static async Task<string> CreateAsync(string parent, string name = "repo", IReadOnlyDictionary<string, string>? variables = null)
    {
        var folder = Path.Combine(parent, name);
        Directory.CreateDirectory(folder);
        await RunWithAsync(variables, folder, "init", "-b", "main");
        await RunWithAsync(variables, folder, "config", "user.name", "Repo Owner");
        await RunWithAsync(variables, folder, "config", "user.email", "owner@repo.test");
        await RunWithAsync(variables, folder, "config", "commit.gpgsign", "false");
        await CommitFileAsync(folder, "README.md", "hello\n", "add readme", variables);
        return folder;
    }

    public static async Task CommitFileAsync(
        string folder, string file, string content, string message, IReadOnlyDictionary<string, string>? variables = null)
    {
        await File.WriteAllTextAsync(Path.Combine(folder, file), content, TestContext.Current.CancellationToken);
        await RunWithAsync(variables, folder, "add", file);
        await RunWithAsync(variables, folder, "commit", "-m", message);
    }

    public static Task<string> RunAsync(string folder, params string[] arguments) => RunWithAsync(null, folder, arguments);

    public static async Task<string> RunWithAsync(IReadOnlyDictionary<string, string>? variables, string folder, params string[] arguments) =>
        (await Git.RunAsync(folder, arguments, TestContext.Current.CancellationToken, variables: variables)).EnsureSuccess().Output.Trim();
}
