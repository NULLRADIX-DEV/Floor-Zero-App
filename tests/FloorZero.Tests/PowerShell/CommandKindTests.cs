using FloorZero.PowerShell;

namespace FloorZero.Tests.PowerShell;

public sealed class CommandKindTests
{
    [Theory]
    [InlineData("Set-Content a x", "set-content")]
    [InlineData("Get-Service x", "get-service")]
    [InlineData("dotnet test -c Release", "dotnet test")]
    [InlineData("DOTNET.EXE Test", "dotnet test")]
    [InlineData("npm install", "npm install")]
    [InlineData("rtk dotnet test", "rtk dotnet")]
    [InlineData("gh pr view 5", "gh pr view")]
    [InlineData("rg pattern src", "rg")]
    [InlineData("curl.exe https://example.org", "curl")]
    [InlineData("dotnet", "dotnet")]
    [InlineData("Deploy-App x", "deploy-app")]
    [InlineData("Build-All x", "build-all")]
    [InlineData("Redo-Step x", "redo-step")]
    [InlineData("Assert-True x", "assert-true")]
    public void Subcommand_is_part_of_the_kind(string text, string kind) => Assert.Equal([kind], ScriptText.Read(text).Kinds);

    [Theory]
    [InlineData("npm run build", "npm run build")]
    [InlineData("docker compose up -d", "docker compose up")]
    [InlineData("docker volume ls", "docker volume ls")]
    [InlineData("docker system df", "docker system df")]
    [InlineData("yarn run lint", "yarn run lint")]
    [InlineData("dotnet tool list", "dotnet tool list")]
    [InlineData("dotnet ef database update", "dotnet ef database")]
    public void Group_words_take_one_more_word(string text, string kind) => Assert.Equal([kind], ScriptText.Read(text).Kinds);

    [Theory]
    [InlineData("git -C src -c user.name=x add .", "git add")]
    [InlineData("git --no-pager stash", "git stash")]
    [InlineData("docker --context x ps", "docker ps")]
    public void Options_of_git_before_the_subcommand_are_skipped(string text, string kind) => Assert.Equal([kind], ScriptText.Read(text).Kinds);

    [Theory]
    [InlineData("node --version", "node --version")]
    [InlineData("dotnet --INFO", "dotnet --info")]
    public void Only_an_option_is_part_of_the_kind(string text, string kind) => Assert.Equal([kind], ScriptText.Read(text).Kinds);

    [Theory]
    [InlineData("alpha l\u00E4uft")]
    [InlineData("l\u00E4uft")]
    [InlineData("alpha $x")]
    [InlineData("alpha 'a b'")]
    [InlineData("npm run $x")]
    public void Long_or_non_ascii_text_says_no_kind(string text) => AssertNoKind(text);

    [Fact]
    public void Kind_of_more_than_200_characters_is_asked_each_time() => AssertNoKind("alpha " + new string('a', 200));

    [Theory]
    [InlineData("timeout 5 dotnet run")]
    [InlineData("env python x.py")]
    [InlineData("sudo python x.py")]
    [InlineData("nohup dotnet run")]
    [InlineData("rtk proxy dotnet test")]
    [InlineData("rtk err dotnet test")]
    [InlineData("rtk summary dotnet test")]
    [InlineData("rtk python x.py")]
    [InlineData("rtk timeout 5 dotnet run")]
    [InlineData("npx node x.js")]
    [InlineData("yarn exec python x.py")]
    [InlineData("pnpm dlx python@3 x.py")]
    public void Program_that_starts_another_says_no_kind(string text) => AssertNoKind(text);

    [Theory]
    [InlineData("npx prettier --check .", "npx prettier")]
    [InlineData("yarn exec eslint", "yarn exec eslint")]
    [InlineData("yarn run build", "yarn run build")]
    [InlineData("pnpm dlx cowsay x", "pnpm dlx cowsay")]
    [InlineData("npm x eslint", "npm x eslint")]
    public void Package_runner_names_what_it_starts(string text, string kind) => Assert.Equal([kind], ScriptText.Read(text).Kinds);

    [Theory]
    [InlineData("docker compose -f a.yml up")]
    [InlineData("gh api /repos/acme/x")]
    public void Command_without_a_kind_is_not_unread(string text)
    {
        var reading = ScriptText.Read(text);

        Assert.Empty(reading.EachTime);
        Assert.NotEmpty(reading.NoKind);
    }

    private static void AssertNoKind(string text)
    {
        var reading = ScriptText.Read(text);

        Assert.NotEmpty(reading.NoKind);
        Assert.Empty(reading.Kinds);
    }
}
