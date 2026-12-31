using System.Text.Json;
using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardBlockedAddressTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("github.com/acme", "git clone https://github.com/acme/tool.git")]
    [InlineData("github.com/acme", "git clone git@github.com:acme/tool.git")]
    [InlineData("github.com/acme", "git fetch ssh://git@github.com:22/acme/tool")]
    [InlineData("github.com/acme", "git clone https://someone@GitHub.com/Acme/tool")]
    [InlineData("github.com/acme", "curl https://github.com//acme/tool")]
    [InlineData("github.com/acme", "curl https://github.com/%61cme/tool")]
    [InlineData("github.com/acme", "git remote add other https://www.github.com/acme/tool")]
    [InlineData("github.com/acme", "URL=https://github.com/acme/tool; git clone \"$URL\" x")]
    [InlineData("github.com/acme", "ssh host \"git clone https://github.com/acme/tool\"")]
    [InlineData("github.com/acme", "gh repo clone acme/tool")]
    [InlineData("github.com/acme", "gh api repos/acme/tool")]
    [InlineData("github.com/acme", "gh api /orgs/acme/repos")]
    [InlineData("github.com/acme", "gh -R acme/tool pr list")]
    [InlineData("github.com/acme", "gh pr list --repo=acme/tool")]
    [InlineData("github.com/acme", "gh pr list -Racme/tool")]
    [InlineData("https://github.com/acme", "git clone https://github.com/acme/tool")]
    [InlineData("git@github.com:acme", "git clone https://github.com/acme/tool")]
    [InlineData("acme/tool", "git clone https://github.com/acme/tool.git")]
    [InlineData("acme/tool", "gh repo view acme/tool")]
    [InlineData("git.example.org:8443/acme", "git clone https://git.example.org/acme/tool")]
    [InlineData("git.example.org/acme", "git clone https://git.example.org:8443/acme/tool")]
    [InlineData("git.example.org/acme", "git clone git.example.org:acme/tool")]
    [InlineData("*.example.org", "curl https://git.example.org/a")]
    [InlineData("example.org.", "curl https://example.org/a")]
    [InlineData("bücher.example", "curl https://xn--bcher-kva.example/a")]
    [InlineData("github.com/acme", "gh api users/acme/repos")]
    [InlineData("github.com/acme", "curl https://api.github.com/users/acme")]
    [InlineData("github.com/acme", "curl https://api.github.com/orgs/acme")]
    public void A_blocked_address_is_stopped(string entry, string command) => Assert.Equal("blocked", Bash(entry, command).Rule);

    [Theory]
    [InlineData("github.com/acme", "ls src/acme")]
    [InlineData("github.com/acme", "cat acme/tool.txt")]
    [InlineData("github.com/acme", "gh repo view other/acme")]
    [InlineData("github.com/acme", "gh api repos/other/acme")]
    [InlineData("github.com/acme", "git clone https://github.com/acme-labs/tool")]
    [InlineData("github.com/acme", "git clone https://github.com/acme.tools/x")]
    [InlineData("github.com/acme", "git clone https://notgithub.com/acme/tool")]
    [InlineData("github.com/acme", "git clone https://github.com/acme.github/x")]
    [InlineData("github.com/acme", "git clone https://github.com/other/acme")]
    [InlineData("github.com/acme/tool", "git clone https://github.com/acme/tools")]
    [InlineData("github.com/acme/tool", "gh repo view acme/other")]
    [InlineData("git.example.org/acme", "gh repo view acme/tool")]
    [InlineData("github.com/acme", "git commit -m \"see https://github.com/acme/tool\"")]
    [InlineData("github.com/acme", "gh api users/other/repos")]
    [InlineData("github.com/acme", "curl https://raw.githubusercontent.com/other/acme/main/a.txt")]
    [InlineData("github.com/acme", "curl https://api.github.com/orgs/acme-labs")]
    public void Another_address_passes(string entry, string command) => Assert.Equal("default", Bash(entry, command).Rule);

    [Theory]
    [InlineData("WebFetch", """{"url":"https://github.com/acme/tool"}""")]
    [InlineData("mcp__web__get", """{"url":"https://github.com/acme/tool"}""")]
    public void A_blocked_address_is_stopped_in_other_tools(string tool, string input) =>
        Assert.Equal("blocked", Decide("github.com/acme", tool, JsonDocument.Parse(input).RootElement.Clone()).Rule);

    [Theory]
    [InlineData("github.com/a b")]
    [InlineData("github.com/acme?x")]
    [InlineData("nonsense entry")]
    [InlineData("https://user:secret@@host")]
    [InlineData("{work}")]
    public void An_unreadable_entry_stops_every_call(string entry)
    {
        var decision = Bash(_world.Expand(entry), "ls");

        Assert.Equal((Verdict.Deny, "blocked"), (decision.Verdict, decision.Rule));
        Assert.Contains("nicht lesbar", decision.Reason, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", decision.Reason, StringComparison.Ordinal);
    }

    private GuardDecision Bash(string entry, string command) => Decide(entry, "Bash", JsonSerializer.SerializeToElement(new { command }));

    private GuardDecision Decide(string entry, string tool, JsonElement input) =>
        GuardPolicy.Decide(new ToolRequest("s1", tool, input, _world.Work), _world.Scope() with { BlockedHosts = [entry] });
}
