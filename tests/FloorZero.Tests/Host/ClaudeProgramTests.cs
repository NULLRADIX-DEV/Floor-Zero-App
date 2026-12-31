using FloorZero.Host;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Host;

[Collection(typeof(EnvironmentCollection))]
public sealed class ClaudeProgramTests : IDisposable
{
    private const string ScriptVariable = "FAKE_CLAUDE_SCRIPT";
    private const string LogVariable = "FAKE_CLAUDE_LOG";

    private static readonly string Name = OperatingSystem.IsWindows() ? "claude.exe" : "claude";

    private readonly TempFolder _folder = new();
    private readonly FloorZeroHome _home = new();

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(ScriptVariable, null);
        Environment.SetEnvironmentVariable(LogVariable, null);
        _home.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public void Claude_is_found_on_the_path()
    {
        var program = CreateFile("tools", Name);

        var found = ClaudeProgram.Find(string.Join(Path.PathSeparator, InFolder("empty"), InFolder("tools")), InFolder("profile"));

        Assert.Equal(program, found);
    }

    [Fact]
    public void Claude_is_found_in_the_usual_install_folder()
    {
        var program = CreateFile(Path.Combine("profile", ".local", "bin"), Name);

        Assert.Equal(program, ClaudeProgram.Find(null, InFolder("profile")));
    }

    [Fact]
    public void Relative_path_entries_are_ignored()
    {
        var program = CreateFile(Path.Combine("profile", ".local", "bin"), Name);
        CreateFile("current", Name);
        var before = Environment.CurrentDirectory;
        Environment.CurrentDirectory = InFolder("current");
        try
        {
            Assert.Equal(program, ClaudeProgram.Find(".", InFolder("profile")));
        }
        finally
        {
            Environment.CurrentDirectory = before;
        }
    }

    [Fact]
    public void Missing_claude_is_an_error_with_the_next_step()
    {
        var error = Assert.Throws<HostException>(() => ClaudeProgram.Find(InFolder("empty"), InFolder("profile")));

        Assert.Contains("nicht gefunden", error.Message);
        Assert.Contains("installieren", error.Message);
    }

    [Fact]
    public void Claude_cmd_is_refused()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows has claude.cmd");
        CreateFile("npm", "claude.cmd");

        var error = Assert.Throws<HostException>(() => ClaudeProgram.Find(InFolder("npm"), InFolder("profile")));

        Assert.Contains("claude.cmd", error.Message);
        Assert.Contains("native", error.Message);
    }

    [Fact]
    public void Exe_wins_over_an_earlier_cmd()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows has claude.cmd");
        CreateFile("npm", "claude.cmd");
        var program = CreateFile("native", "claude.exe");

        var found = ClaudeProgram.Find(string.Join(Path.PathSeparator, InFolder("npm"), InFolder("native")), InFolder("profile"));

        Assert.Equal(program, found);
    }

    [Fact]
    public async Task Tested_version_gives_no_warning()
    {
        Answer("2.1.353 (Claude Code)");

        Assert.Null(await VersionAsync());
    }

    [Fact]
    public async Task Other_claude_version_is_a_warning()
    {
        Answer("2.1.400 (Claude Code)");

        var warning = await VersionAsync();

        Assert.Contains("2.1.400", warning);
        Assert.Contains("2.1.353", warning);
    }

    [Fact]
    public async Task Unreadable_version_is_a_warning()
    {
        Answer("no number here");

        Assert.Contains("2.1.353", await VersionAsync());
    }

    [Fact]
    public async Task Version_call_that_hangs_is_a_warning()
    {
        Script(FakeClaudeScript.Hang);

        var warning = await ClaudeProgram.VersionAsync(FakeClaude.Path, TestContext.Current.CancellationToken, TimeSpan.FromSeconds(1));

        Assert.Contains("2.1.353", warning);
    }

    [Fact]
    public async Task Program_that_does_not_start_is_a_warning()
    {
        var warning = await ClaudeProgram.VersionAsync(InFolder("missing"), TestContext.Current.CancellationToken);

        Assert.Contains("2.1.353", warning);
    }

    [Fact]
    public async Task Version_call_gets_the_environment_of_every_claude_process()
    {
        var log = InFolder("fake.log");
        Environment.SetEnvironmentVariable(LogVariable, log);
        Answer("2.1.353 (Claude Code)");

        await VersionAsync();

        var written = File.ReadAllText(log);
        Assert.Contains("\"--version\"", written);
        Assert.Contains("\"CLAUDE_CODE_DISABLE_AUTO_MEMORY\":\"1\"", written);
        Assert.Contains("\"DISABLE_AUTOUPDATER\":\"1\"", written);
    }

    private Task<string?> VersionAsync() => ClaudeProgram.VersionAsync(FakeClaude.Path, TestContext.Current.CancellationToken);

    private void Answer(string line) => Script(FakeClaudeScript.Raw(line));

    private void Script(string instruction)
    {
        var script = InFolder("fake.script");
        File.WriteAllText(script, instruction);
        Environment.SetEnvironmentVariable(ScriptVariable, script);
    }

    private string InFolder(string name) => Path.Combine(_folder.Path, name);

    private string CreateFile(string folder, string name)
    {
        var path = Path.Combine(Directory.CreateDirectory(InFolder(folder)).FullName, name);
        File.WriteAllText(path, "");
        return path;
    }
}
