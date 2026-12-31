using System.Text.Json;
using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardFolderAboveTests : IDisposable
{
    private readonly GuardWorld _world = new();

    private string Home => Path.Combine(_world.Root, "home");

    private string Own => Path.Combine(Home, "trees", "one");

    public GuardFolderAboveTests() => Directory.CreateDirectory(Own);

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("Write", "a.txt")]
    [InlineData("Write", "{own}/src/a.txt")]
    [InlineData("Bash", "echo x > a.txt")]
    [InlineData("Bash", "dotnet build")]
    [InlineData("Bash", "rm -rf bin obj")]
    [InlineData("Bash", "python -c \"open('{own}/a.txt', 'w')\"")]
    [InlineData("Bash", "cat \"$NAME\" {own}/a.txt")]
    public void Work_in_the_own_worktree_is_free(string tool, string argument) =>
        Assert.Equal("default", Decide(tool, argument).Rule);

    [Theory]
    [InlineData("Write", "{own}/.claude/settings.json")]
    [InlineData("Write", "{home}/settings.json")]
    [InlineData("Write", "{home}/trees/two/a.txt")]
    [InlineData("Bash", "echo x > {home}/settings.json")]
    [InlineData("Bash", "echo x > ../two/a.txt")]
    [InlineData("Bash", "echo x > {home}/trees/one2/a.txt")]
    [InlineData("Bash", "rm -rf ..")]
    [InlineData("Bash", "python -c \"open('{home}/settings.json', 'w')\"")]
    [InlineData("Bash", "python -c \"open('{home}/trees/two/a.txt', 'w')\"")]
    [InlineData("Bash", "python -c \"open('{home}/trees/one2/a.txt', 'w')\"")]
    [InlineData("Bash", "python -c \"open('{own}/../../../settings.json', 'w')\"")]
    public void Everything_else_in_the_folder_above_stays_protected(string tool, string argument) =>
        Assert.Equal("guard", Decide(tool, argument).Rule);

    [Theory]
    [InlineData("git add .")]
    [InlineData("git restore .")]
    [InlineData("dotnet build .")]
    [InlineData("dotnet format .")]
    [InlineData("npx prettier --write .")]
    [InlineData("npx eslint .")]
    [InlineData("pytest .")]
    [InlineData("docker build .")]
    public void A_command_on_the_whole_worktree_passes(string command) => Assert.Equal("default", Decide("Bash", command).Rule);

    [Theory]
    [InlineData("rm -rf .")]
    [InlineData("rm -rf *")]
    [InlineData("git clean -fdx")]
    [InlineData("mv .claude x")]
    [InlineData("git add .claude")]
    [InlineData("npx prettier --write .claude")]
    [InlineData("node x.js .claude/settings.json")]
    [InlineData("node x.js ..")]
    public void The_settings_in_the_worktree_stay_protected(string command) => Assert.Equal("guard", Decide("Bash", command).Rule);

    [Theory]
    [InlineData("+x")]
    [InlineData("@2")]
    [InlineData("#x")]
    [InlineData(",x")]
    public void A_neighbour_whose_name_goes_on_is_protected(string rest) =>
        Assert.Equal("guard", Decide("Bash", $"python -c \"open('{{home}}/trees/one{rest}/a', 'w')\"").Rule);

    [Theory]
    [InlineData("python -c \"import os; os.chdir('{own}')\"")]
    [InlineData("python -c \"print('{own}: done')\"")]
    [InlineData("python -c \"x = '{own};{own} y'\"")]
    public void The_own_worktree_is_free_where_its_name_ends(string command) => Assert.Equal("default", Decide("Bash", command).Rule);

    private GuardDecision Decide(string tool, string argument)
    {
        var text = argument.Replace("{own}", Own).Replace("{home}", Home);
        if (tool == "Bash") text = text.Replace('\\', '/');
        object input = tool == "Bash" ? new { command = text } : new { file_path = text };
        var scope = _world.Scope() with { WorkFolder = Own, ProtectedPaths = [Home, Path.Combine(Own, ".claude")] };
        return GuardPolicy.Decide(new ToolRequest("s1", tool, JsonSerializer.SerializeToElement(input), Own), scope);
    }
}
