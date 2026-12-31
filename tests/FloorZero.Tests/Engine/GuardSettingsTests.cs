using System.Text.Json;
using FloorZero.Engine.Claude;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class GuardSettingsTests : IDisposable
{
    private static readonly string[] Stages = ["PreToolUse", "PermissionRequest"];

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Settings_hold_both_stages()
    {
        var program = Path.Combine(_folder.Path, "guard");

        var settings = Read(GuardSettings.Create(program));

        Assert.False(settings.GetProperty("disableAllHooks").GetBoolean());
        Assert.True(settings.GetProperty("disableSkillShellExecution").GetBoolean());
        Assert.Equal(Stages, settings.GetProperty("hooks").EnumerateObject().Select(stage => stage.Name));
        foreach (var stage in Stages)
        {
            var group = Assert.Single(settings.GetProperty("hooks").GetProperty(stage).EnumerateArray().ToList());
            Assert.Equal("*", group.GetProperty("matcher").GetString());
            var hook = Assert.Single(group.GetProperty("hooks").EnumerateArray().ToList());
            Assert.Equal("command", hook.GetProperty("type").GetString());
            Assert.Equal("bash", hook.GetProperty("shell").GetString());
            Assert.Equal("block", hook.GetProperty("onFailure").GetString());
            Assert.Equal(30, hook.GetProperty("timeout").GetInt32());
            Assert.Equal($"\"{program.Replace('\\', '/')}\"", hook.GetProperty("command").GetString());
        }
    }

    [Fact]
    public async Task Settings_command_runs_from_folder_with_blank()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_folder.Path, "gü ard")).FullName;
        foreach (var file in Directory.EnumerateFiles(AppContext.BaseDirectory, "FloorZero.Guard*"))
        {
            File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
        }

        var settings = Read(GuardSettings.Create(Path.Combine(folder, Path.GetFileName(GuardProgram.Path))));
        var command = settings.GetProperty("hooks").GetProperty("PreToolUse")[0].GetProperty("hooks")[0].GetProperty("command").GetString()!;
        await using var host = await FakeGuardHost.StartAsync(200, """{"event":"PreToolUse","decision":"deny","reason":"nein"}""");
        var bash = GitBash.Command(command, folder);
        GuardProgram.Prepare(bash, GuardProgram.Environment(host.Url));

        var result = await GuardProgram.RunAsync(bash, GuardProgram.HookInput);

        Assert.Equal((0, string.Empty), (result.ExitCode, result.Error));
        Assert.Contains("\"permissionDecision\":\"deny\"", result.Output);
    }

    [Theory]
    [InlineData("a$b")]
    [InlineData("a`b")]
    [InlineData("a\"b")]
    [InlineData("a'b")]
    [InlineData("a\nb")]
    [InlineData("a\rb")]
    public void Path_with_dollar_is_refused(string name) =>
        Assert.Throws<ArgumentException>(() => GuardSettings.Create(Path.Combine(_folder.Path, name)));

    [Theory]
    [InlineData("")]
    [InlineData("guard")]
    [InlineData(null)]
    public void Relative_program_path_is_refused(string? program) => Assert.ThrowsAny<ArgumentException>(() => GuardSettings.Create(program!));

    private static JsonElement Read(string settings)
    {
        using var document = JsonDocument.Parse(settings);
        return document.RootElement.Clone();
    }
}
