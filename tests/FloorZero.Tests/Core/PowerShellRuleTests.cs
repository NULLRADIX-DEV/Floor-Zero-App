using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class PowerShellRuleTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Fact]
    public void Call_without_a_reading_is_unclear()
    {
        var decision = Decide("Get-ChildItem", null);

        Assert.Equal("unclear", decision.Rule);
        Assert.Equal(Verdict.Deny, decision.Verdict);
    }

    [Fact]
    public void Kinds_are_asked_together()
    {
        var decision = Decide("x", Reading("tee a.txt", kinds: ["set-content", "out-file", "set-content"]));

        Assert.Equal("powershell", decision.Rule);
        Assert.Equal(Verdict.AskCeo, decision.Verdict);
        Assert.Equal([new StandingKind("set-content"), new StandingKind("out-file")], decision.Kinds);
        Assert.Contains("set-content, out-file", decision.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Reading_without_kinds_passes() => Assert.Equal(Verdict.Allow, Decide("x", Reading("ls .")).Verdict);

    [Fact]
    public void Each_time_reason_has_no_kinds()
    {
        var decision = Decide("x", Reading("echo a", kinds: ["set-content"], eachTime: ["nicht lesbar"]));

        Assert.Equal("powershell", decision.Rule);
        Assert.Equal(Verdict.AskCeo, decision.Verdict);
        Assert.Empty(decision.Kinds);
        Assert.Contains("nicht lesbar", decision.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Deny_rule_wins_over_the_question()
    {
        var decision = Decide("x", Reading("tee ../guard/hook.cmd", kinds: ["set-content"]));

        Assert.Equal("guard", decision.Rule);
        Assert.Empty(decision.Kinds);
    }

    [Theory]
    [InlineData("tee src/a.cs", "set-content", Verdict.Deny)]
    [InlineData("invoke-command host", "invoke-command", Verdict.Deny)]
    [InlineData("ls .", null, Verdict.Allow)]
    public void Reading_role_is_held_in_powershell_too(string command, string? kind, Verdict verdict)
    {
        var call = Call(command, Reading(command, kinds: kind is null ? [] : [kind]));

        Assert.Equal(verdict, GuardPolicy.Decide(call, _world.Scope() with { ReadOnly = true }).Verdict);
    }

    [Fact]
    public void Delete_question_wins_and_has_no_kinds()
    {
        var decision = Decide("x", Reading("rm -r ../outside", kinds: ["remove-item"]));

        Assert.Equal("delete", decision.Rule);
        Assert.Empty(decision.Kinds);
    }

    [Theory]
    [InlineData("& $x git push")]
    [InlineData("& $x g`it push")]
    [InlineData("iex 'docker.exe volume rm a'")]
    [InlineData("& $x mysql")]
    [InlineData("& $x stripe")]
    [InlineData("& $x restic")]
    [InlineData("& $x borg")]
    [InlineData("& $x clips")]
    public void Git_in_an_unread_text_is_denied(string text) =>
        Assert.Equal("unclear", Decide(text, Reading("echo", eachTime: ["x"])).Rule);

    [Fact]
    public void Listed_program_in_an_unread_text_is_denied_and_is_an_ordinary_question_without_the_list()
    {
        const string text = "& $x Clip-Kit";

        var listed = Decide(text, Reading("echo", eachTime: ["x"]));
        var unlisted = GuardPolicy.Decide(Call(text, Reading("echo", eachTime: ["x"])), _world.Scope() with { PublishPrograms = [] });

        Assert.Equal(("unclear", Verdict.Deny), (listed.Rule, listed.Verdict));
        Assert.Contains("clip-kit", listed.Reason, StringComparison.Ordinal);
        Assert.Equal(("powershell", Verdict.AskCeo), (unlisted.Rule, unlisted.Verdict));
    }

    [Fact]
    public void Unread_text_that_names_the_guard_folder_is_denied() =>
        Assert.Equal("guard", Decide("& $x " + _world.Protected, Reading("echo", eachTime: ["x"])).Rule);

    [Fact]
    public void Script_that_names_the_guard_folder_is_denied()
    {
        Write("build.ps1", "Get-Content " + _world.Protected);

        Assert.Equal("guard", Decide("x", Reading("./build.ps1")).Rule);
    }

    [Fact]
    public void Script_above_the_size_limit_is_denied()
    {
        using (var file = File.Create(Path.Combine(_world.Work, "big.ps1"))) file.SetLength(CalledFile.MaxBytes + 1);

        Assert.Equal("unclear", Decide("x", Reading("./big.ps1")).Rule);
    }

    [Fact]
    public void Called_script_is_a_kind_with_its_hash()
    {
        var path = Write("build.ps1", "dotnet build");

        var decision = Decide("x", Reading("./build.ps1"));

        Assert.Equal([new StandingKind(Name(path), Hash(path))], decision.Kinds);
    }

    [Fact]
    public void Changed_script_is_another_kind()
    {
        Write("build.ps1", "dotnet build");
        var before = Assert.Single(Decide("x", Reading("./build.ps1")).Kinds);

        Write("build.ps1", "dotnet test");
        var after = Assert.Single(Decide("x", Reading("./build.ps1")).Kinds);

        Assert.Equal(before.Name, after.Name);
        Assert.NotEqual(before.ContentHash, after.ContentHash);
    }

    [Theory]
    [InlineData("./missing.ps1")]
    [InlineData("./build")]
    [InlineData("./notes.txt")]
    public void Missing_script_is_denied(string program)
    {
        Write("build", "x");
        Write("notes.txt", "x");

        Assert.Equal("unclear", Decide("x", Reading(program)).Rule);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Script_that_names_a_blocked_folder_is_denied(bool wide)
    {
        Write("build.ps1", "Get-Content " + _world.Blocked, wide ? Encoding.Unicode : Encoding.UTF8);

        Assert.Equal("blocked", Decide("x", Reading("./build.ps1")).Rule);
    }

    [Fact]
    public void Program_in_the_work_folder_is_a_kind_of_its_own()
    {
        var path = Write("git.exe", "x");

        var decision = Decide("x", Reading("./git.exe status"));

        Assert.Equal([new StandingKind(Name(path), Hash(path))], decision.Kinds);
    }

    [Fact]
    public void Long_path_is_asked_each_time()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows limits paths before");
        var folder = string.Join('/', Enumerable.Repeat(new string('a', 100), 5));
        Directory.CreateDirectory(Path.Combine(_world.Work, folder));
        Write(folder + "/a.ps1", "x");

        var decision = Decide("x", Reading($"./{folder}/a.ps1"));

        Assert.Equal("powershell", decision.Rule);
        Assert.Empty(decision.Kinds);
    }

    private static PowerShellReading Reading(string command, string[]? kinds = null, string[]? eachTime = null) =>
        new([.. command.Split(' ').Select(word => new ShellToken(TokenKind.Word, word))], kinds ?? [], eachTime ?? [], [], []);

    private GuardDecision Decide(string text, PowerShellReading? reading) => GuardPolicy.Decide(Call(text, reading), _world.Scope());

    private ToolRequest Call(string text, PowerShellReading? reading) =>
        new("s1", "PowerShell", JsonSerializer.SerializeToElement(new { command = text }), _world.Work) { PowerShell = reading };

    private string Write(string name, string content, Encoding? encoding = null)
    {
        var path = Path.GetFullPath(Path.Combine(_world.Work, name));
        File.WriteAllText(path, content, encoding ?? Encoding.UTF8);
        return path;
    }

    private static string Name(string path) => OperatingSystem.IsWindows() ? path.ToLowerInvariant() : path;

    private static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
}
