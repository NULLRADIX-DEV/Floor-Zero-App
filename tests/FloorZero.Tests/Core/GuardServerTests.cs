using System.Text.Json;
using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardServerTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("mcp__blocked__list_items", "{}")]
    [InlineData("mcp__Blocked__list_items", "{}")]
    [InlineData("mcp__my-blocked-server__get", "{}")]
    [InlineData("ReadMcpResourceTool", """{"server":"blocked","uri":"item://1"}""")]
    [InlineData("ListMcpResourcesTool", """{"server":"BLOCKED"}""")]
    public void Blocked_server_is_stopped(string tool, string input) => Stopped(Servers(tool, input));

    [Theory]
    [InlineData("mcp__files__list_items", "{}")]
    [InlineData("mcp__files__blocked", "{}")]
    [InlineData("ReadMcpResourceTool", """{"server":"files","uri":"item://1"}""")]
    [InlineData("ListMcpResourcesTool", "{}")]
    public void Other_server_passes(string tool, string input) => Assert.Equal("default", Servers(tool, input).Rule);

    [Theory]
    [InlineData("BLOCKED")]
    [InlineData(" Blocked ")]
    public void Name_in_another_letter_case_is_stopped(string name) => Stopped(Servers([name]));

    [Fact]
    public void Blank_entry_stops_nothing() => Assert.Equal(Verdict.Allow, Servers(["", "  "]).Verdict);

    [Fact]
    public void Empty_list_lets_a_server_pass() => Assert.Equal(Verdict.Allow, Servers([]).Verdict);

    [Theory]
    [InlineData("""{"owner":"acme"}""")]
    [InlineData("""{"org":"ACME"}""")]
    [InlineData("""{"organization":"acme"}""")]
    [InlineData("""{"user":"acme"}""")]
    [InlineData("""{"Username":"acme"}""")]
    [InlineData("""{"namespace":"acme/tools"}""")]
    [InlineData("""{"workspace_slug":"acme"}""")]
    [InlineData("""{"owner":"acme","repo":"shop"}""")]
    [InlineData("""{"repo":"acme/shop"}""")]
    [InlineData("""{"repository":"Acme/Shop.git"}""")]
    [InlineData("""{"full_name":"acme/shop"}""")]
    [InlineData("""{"project":"https://github.com/acme/shop"}""")]
    [InlineData("""{"repository_name":"git@github.com:acme/shop.git"}""")]
    [InlineData("""{"slug":"github.com/acme/shop"}""")]
    [InlineData("""{"repo":"https://api.github.com/repos/acme/shop"}""")]
    public void Blocked_owner_in_a_field_is_stopped(string input) => Stopped(Field("github.com/acme", input));

    [Theory]
    [InlineData("""{"owner":"acme","repo":"shop"}""")]
    [InlineData("""{"owner":"Acme","repo_name":"SHOP"}""")]
    [InlineData("""{"org":"acme","repository":"shop.git"}""")]
    [InlineData("""{"owner":"acme","owner_id":1,"name":"x","repo":"shop"}""")]
    [InlineData("""{"full_name":"acme/shop"}""")]
    [InlineData("""{"repo":"https://github.com/acme/shop/issues/1"}""")]
    public void Blocked_repo_in_two_fields_is_stopped(string input) => Stopped(Field("github.com/acme/shop", input));

    [Theory]
    [InlineData("""{"owner":"acme","repo":"docs"}""")]
    [InlineData("""{"owner":"acme"}""")]
    [InlineData("""{"repo":"shop"}""")]
    [InlineData("""{"repo":"acme/docs"}""")]
    [InlineData("""{"owner":"acme","repo":"shop-old"}""")]
    [InlineData("""{"a":{"owner":"acme"},"b":{"repo":"shop"}}""")]
    public void Other_repo_of_the_owner_passes(string input) => Assert.Equal("default", Field("github.com/acme/shop", input).Rule);

    [Theory]
    [InlineData("""{"owner":{"login":"acme"}}""")]
    [InlineData("""{"query":{"filter":{"owner":"acme"}}}""")]
    [InlineData("""{"items":[{"id":1},{"repo":"acme/shop"}]}""")]
    [InlineData("""{"repository":{"name":"x","owner":{"login":"Acme"}}}""")]
    public void Nested_owner_is_stopped(string input) => Stopped(Field("github.com/acme", input));

    [Theory]
    [InlineData("""{"owner":"acme-labs"}""")]
    [InlineData("""{"owner":"ac","repo":"me"}""")]
    [InlineData("""{"repo":"other/acme"}""")]
    [InlineData("""{"repo":"acme-labs/shop"}""")]
    [InlineData("""{"title":"acme","name":"acme"}""")]
    [InlineData("""{"owner":{"login":"other"}}""")]
    public void Similar_owner_passes(string input) => Assert.Equal("default", Field("github.com/acme", input).Rule);

    [Theory]
    [InlineData("gh repo list acme")]
    [InlineData("gh repo list Acme --limit 5")]
    [InlineData("gh repo ls --json name acme")]
    [InlineData("gh search repos --owner acme")]
    [InlineData("gh search code text --owner=acme")]
    [InlineData("gh search issues --owner other,acme")]
    public void Repo_list_of_a_blocked_owner_is_stopped(string command) => Stopped(Bash("github.com/acme", command));

    [Theory]
    [InlineData("github.com/acme", "curl https://raw.githubusercontent.com/acme/shop/main/a.txt")]
    [InlineData("github.com/acme/shop", "curl https://raw.githubusercontent.com/Acme/Shop/main/a.txt")]
    [InlineData("github.com/acme", "curl -L https://codeload.github.com/acme/shop/zip/refs/heads/main")]
    public void Raw_content_of_a_blocked_owner_is_stopped(string entry, string command) => Stopped(Bash(entry, command));

    [Theory]
    [InlineData("github.com/acme", """gh api graphql -f query='query { organization(login: "acme") { id } }'""")]
    [InlineData("github.com/acme", """gh api graphql -f query='query { search(query: "org:acme is:open", type: ISSUE) { issueCount } }'""")]
    [InlineData("github.com/acme", """gh api graphql -f query='query($owner: String!) { repositoryOwner(login: $owner) { id } }' -f owner=acme""")]
    [InlineData("github.com/acme/shop", """gh api graphql -f query='query { repository(owner: "Acme", name: "shop") { id } }'""")]
    [InlineData("github.com/acme/shop", """gh api graphql -f query='query($o: String!, $n: String!) { repository(owner: $o, name: $n) { id } }' -F o=acme -F n=shop""")]
    [InlineData("github.com/acme/shop", """gh api graphql -f query='query { search(query: "repo:acme/shop", type: ISSUE) { issueCount } }'""")]
    public void Graphql_with_a_blocked_owner_is_stopped(string entry, string command) => Stopped(Bash(entry, command));

    [Theory]
    [InlineData("github.com/acme", """gh api graphql -f query='query { organization(login: "acme-labs") { id } }'""")]
    [InlineData("github.com/acme", """gh api graphql -f query='query { viewer { login } }' -f note='ask acme'""")]
    [InlineData("github.com/acme/shop", """gh api graphql -f query='query { repository(owner: "acme", name: "docs") { id } }'""")]
    [InlineData("github.com/acme", "gh repo list acme-labs")]
    [InlineData("github.com/acme", "gh search repos acme --limit 5")]
    [InlineData("github.com/acme/shop", "gh repo list acme")]
    public void Another_owner_in_a_github_call_passes(string entry, string command) => Assert.Equal("default", Bash(entry, command).Rule);

    [Theory]
    [InlineData("""gh search code "x org:acme" """)]
    [InlineData("gh search code x repo:acme/shop")]
    [InlineData("gh search issues user:Acme")]
    [InlineData("gh api \"search/code?q=org:acme\"")]
    [InlineData("gh api \"search/code?q=x+org%3Aacme\"")]
    [InlineData("gh api -X GET search/code -f q=org:acme")]
    [InlineData("gh api -X GET search/issues -f 'q=is:open repo:acme/shop'")]
    [InlineData("curl \"https://api.github.com/search/repositories?q=org:acme\"")]
    [InlineData("curl \"https://api.github.com/search/code?per_page=5&q=x+repo:acme/shop\"")]
    [InlineData("gh project list --owner acme")]
    [InlineData("gh ruleset list --org acme")]
    [InlineData("gh attestation verify a.bin --owner=acme")]
    [InlineData("gh pr list --search \"org:acme\"")]
    [InlineData("gh issue list --search \"repo:acme/shop\"")]
    [InlineData("gh pr list -S \"x org:acme\"")]
    [InlineData("gh pr list --search=\"(org:acme OR org:x)\"")]
    [InlineData("gh search code \"x,org:acme\"")]
    [InlineData("gh search code \"x\norg:acme\"")]
    public void Search_for_a_blocked_owner_is_stopped(string command) => Stopped(Bash("github.com/acme", command));

    [Theory]
    [InlineData("""{"query":"org:acme"}""")]
    [InlineData("""{"q":"is:open repo:acme/shop"}""")]
    [InlineData("""{"q":["org:acme"]}""")]
    [InlineData("""{"query":"x (org:acme OR org:x)"}""")]
    public void Search_words_of_another_server_are_stopped(string input) => Stopped(Field("github.com/acme", input));

    [Theory]
    [InlineData("github.com/acme", "gh search code \"x org:acme-labs\"")]
    [InlineData("github.com/acme", "gh search code acme")]
    [InlineData("github.com/acme/shop", "gh search code x org:acme")]
    [InlineData("github.com/acme/shop", "gh search code x repo:acme/docs")]
    [InlineData("github.com/acme", "curl \"https://api.github.com/search/code?q=org:other\"")]
    [InlineData("github.com/acme", "curl \"https://example.org/search?q=org:acme\"")]
    [InlineData("github.com/acme", "gh project list --owner other")]
    [InlineData("github.com/acme", "gh pr list --search \"-org:acme\"")]
    [InlineData("github.com/acme", "gh pr list --search acme")]
    public void Search_for_another_owner_passes(string entry, string command) => Assert.Equal("default", Bash(entry, command).Rule);

    [Fact]
    public void Program_with_arguments_is_read() =>
        GuardAssert.Rule(_world, "mcp__shell__run", """{"executable":"git","args":["push","-f","origin","main"]}""", "delete");

    private static void Stopped(GuardDecision decision) =>
        Assert.Equal((Verdict.Deny, "blocked"), (decision.Verdict, decision.Rule));

    private GuardDecision Servers(string tool, string input) =>
        Decide(tool, input, _world.Scope() with { BlockedServers = ["", "blocked"] });

    private GuardDecision Servers(string[] names) =>
        Decide("mcp__plugin_x_blocked__list", "{\"x\":1}", _world.Scope() with { BlockedServers = names });

    private GuardDecision Field(string entry, string input) =>
        Decide("mcp__forge__get_repository", input, _world.Scope() with { BlockedHosts = [entry] });

    private GuardDecision Bash(string entry, string command) =>
        Decide("Bash", JsonSerializer.Serialize(new { command }), _world.Scope() with { BlockedHosts = [entry] });

    private GuardDecision Decide(string tool, string input, GuardScope scope) =>
        GuardPolicy.Decide(new ToolRequest("s1", tool, JsonDocument.Parse(input).RootElement.Clone(), _world.Work), scope);
}
