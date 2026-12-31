using FloorZero.Engine.GitHub;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

[Collection(typeof(EnvironmentCollection))]
public sealed class GhProgramTests : IDisposable
{
    private static readonly string Name = OperatingSystem.IsWindows() ? "gh.exe" : "gh";

    private readonly TempFolder _folder = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("GH_REPO", null);
        Environment.SetEnvironmentVariable("GH_HOST", null);
        Environment.SetEnvironmentVariable("CLICOLOR_FORCE", null);
        Environment.SetEnvironmentVariable("GH_FORCE_TTY", null);
        Environment.SetEnvironmentVariable("FAKE_CLAUDE_SCRIPT", null);
        _folder.Dispose();
    }

    [Fact]
    public void Gh_is_found_on_the_path()
    {
        var program = CreateFile("tools");

        Assert.Equal(program, GhProgram.Find(string.Join(Path.PathSeparator, InFolder("empty"), InFolder("tools"))));
    }

    [Fact]
    public void Gh_is_never_taken_from_the_current_folder()
    {
        CreateFile("current");
        var before = Environment.CurrentDirectory;
        Environment.CurrentDirectory = InFolder("current");
        try
        {
            Assert.Throws<GhException>(() => GhProgram.Find("."));
        }
        finally
        {
            Environment.CurrentDirectory = before;
        }
    }

    [Fact]
    public void Gh_runs_in_its_folder_without_a_chosen_repo_or_host()
    {
        Environment.SetEnvironmentVariable("GH_REPO", "acme/docs");
        Environment.SetEnvironmentVariable("GH_HOST", "example.org");

        var info = new GhProgram(InFolder(Name)).StartInfo(["pr", "view", "7"]);

        Assert.Equal(_folder.Path, info.WorkingDirectory);
        Assert.Equal(["pr", "view", "7"], info.ArgumentList);
        Assert.False(info.Environment.ContainsKey("GH_REPO"));
        Assert.False(info.Environment.ContainsKey("GH_HOST"));
        Assert.Equal("1", info.Environment["GH_PROMPT_DISABLED"]);
    }

    [Fact]
    public async Task Gh_that_hangs_is_an_error()
    {
        var script = InFolder("fake.script");
        await File.WriteAllTextAsync(script, FakeClaudeScript.Hang, Ct);
        Environment.SetEnvironmentVariable("FAKE_CLAUDE_SCRIPT", script);

        // The fake claude stands in as a program that never answers
        await Assert.ThrowsAsync<GhException>(() => new GhProgram(FakeClaude.Path, TimeSpan.FromSeconds(1)).RunAsync(["pr"], Ct));
    }

    private string InFolder(string name) => Path.Combine(_folder.Path, name);

    private string CreateFile(string folder)
    {
        var path = Path.Combine(Directory.CreateDirectory(InFolder(folder)).FullName, Name);
        File.WriteAllText(path, "");
        return path;
    }
}
