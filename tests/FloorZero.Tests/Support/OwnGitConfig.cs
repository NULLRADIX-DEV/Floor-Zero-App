namespace FloorZero.Tests.Support;

// A global config for the git calls that get these variables, the process stays as it is
public sealed class OwnGitConfig : IDisposable
{
    private readonly TempFolder _folder = new();

    public OwnGitConfig()
    {
        Path = System.IO.Path.Combine(_folder.Path, "global.gitconfig");
        File.WriteAllText(Path, "");
        Variables = new Dictionary<string, string> { ["GIT_CONFIG_GLOBAL"] = Path, ["GIT_CONFIG_NOSYSTEM"] = "1" };
    }

    public string Path { get; }

    public IReadOnlyDictionary<string, string> Variables { get; }

    public Task<string> CreateRepoAsync(string parent, string name = "repo") => TestRepo.CreateAsync(parent, name, Variables);

    public Task<string> RunAsync(string folder, params string[] arguments) => TestRepo.RunWithAsync(Variables, folder, arguments);

    public Task CommitFileAsync(string folder, string file, string content, string message) =>
        TestRepo.CommitFileAsync(folder, file, content, message, Variables);

    public void Dispose() => _folder.Dispose();
}
