using System.Text.Json;
using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardToolReleaseTests : IDisposable
{
    private const string Rule = "tool";

    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("RemoteTrigger")]
    [InlineData("CronCreate")]
    [InlineData("PushNotification")]
    [InlineData("SendMessage")]
    [InlineData("Workflow")]
    [InlineData("EnterWorktree")]
    [InlineData("SavePlugin")]
    [InlineData("Monitor")]
    [InlineData("mcp_x")]
    public void Unknown_builtin_tool_is_denied(string tool)
    {
        var decision = Decide(tool, "{}");

        Assert.Equal(Verdict.Deny, decision.Verdict);
        Assert.Equal(Rule, decision.Rule);
        Assert.Equal($"Das Werkzeug „{tool}“ ist nicht freigegeben. Arbeite mit den freigegebenen Werkzeugen.", decision.Reason);
    }

    [Theory]
    [InlineData("Agent", "{}")]
    [InlineData("Task", "{}")]
    [InlineData("Bash", "{\"command\":\"ls\"}")]
    [InlineData("BashOutput", "{}")]
    [InlineData("KillShell", "{}")]
    [InlineData("TaskOutput", "{}")]
    [InlineData("TaskStop", "{}")]
    [InlineData("TaskCreate", "{}")]
    [InlineData("TaskUpdate", "{}")]
    [InlineData("TaskList", "{}")]
    [InlineData("TaskGet", "{}")]
    [InlineData("TodoWrite", "{}")]
    [InlineData("Read", "{\"file_path\":\"a.txt\"}")]
    [InlineData("NotebookRead", "{\"notebook_path\":\"a.ipynb\"}")]
    [InlineData("LS", "{\"path\":\".\"}")]
    [InlineData("Write", "{\"file_path\":\"a.txt\"}")]
    [InlineData("Edit", "{\"file_path\":\"a.txt\"}")]
    [InlineData("MultiEdit", "{\"file_path\":\"a.txt\"}")]
    [InlineData("NotebookEdit", "{\"notebook_path\":\"a.ipynb\"}")]
    [InlineData("Glob", "{\"pattern\":\"*.cs\"}")]
    [InlineData("Grep", "{\"pattern\":\"x\"}")]
    [InlineData("LSP", "{}")]
    [InlineData("WebFetch", "{\"url\":\"https://example.org\"}")]
    [InlineData("WebSearch", "{\"query\":\"x\"}")]
    [InlineData("ToolSearch", "{\"query\":\"x\"}")]
    [InlineData("ListMcpResourcesTool", "{}")]
    [InlineData("ReadMcpResourceTool", "{}")]
    public void Known_tool_passes_when_no_rule_matches(string tool, string input) =>
        Assert.Equal("default", Decide(tool, input).Rule);

    [Fact]
    public void Mcp_tool_is_judged_by_its_rules()
    {
        GuardAssert.Rule(_world, "mcp__acme__list_items", "{\"x\":1}", "default");
        GuardAssert.Rule(_world, "mcp__acme__purchase_item", "{\"x\":1}", "spend");
    }

    [Theory]
    [InlineData("bash")]
    [InlineData("READ")]
    [InlineData("webFetch")]
    public void Tool_name_with_other_case_is_denied(string tool) => Assert.Equal(Rule, Decide(tool, "{}").Rule);

    [Fact]
    public void Empty_tool_name_is_denied() => Assert.Equal(Rule, Decide("", "{}").Rule);

    [Fact]
    public void Deny_of_another_rule_keeps_its_name()
    {
        var decision = Decide("Workflow", _world.Expand("{\"path\":\"{blocked}/a.txt\"}", forwardSlashes: true));

        Assert.Equal("blocked", decision.Rule);
    }

    [Fact]
    public void Unknown_tool_is_denied_instead_of_asking() =>
        Assert.Equal(Rule, Decide("Monitor", "{\"command\":\"git push -f origin main\"}").Rule);

    [Fact]
    public void Skill_is_denied()
    {
        var decision = Decide("Skill", "{\"skill\":\"acme\"}");

        Assert.Equal(Rule, decision.Rule);
        Assert.Contains("Skills sind noch nicht freigegeben", decision.Reason, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Agent", "\"remote\"")]
    [InlineData("Agent", "\"worktree\"")]
    [InlineData("Agent", "\"later\"")]
    [InlineData("Agent", "\"\"")]
    [InlineData("Agent", "false")]
    [InlineData("Task", "\"remote\"")]
    [InlineData("Task", "\"worktree\"")]
    [InlineData("Task", "\"later\"")]
    public void Isolated_agent_is_denied(string tool, string isolation)
    {
        var decision = Decide(tool, "{\"prompt\":\"x\",\"isolation\":" + isolation + "}");

        Assert.Equal(Verdict.Deny, decision.Verdict);
        Assert.Equal(Rule, decision.Rule);
        Assert.Contains("ohne isolation", decision.Reason, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Agent", "{\"prompt\":\"x\"}")]
    [InlineData("Agent", "{\"prompt\":\"x\",\"isolation\":null}")]
    [InlineData("Task", "{\"prompt\":\"x\"}")]
    public void Agent_without_isolation_passes(string tool, string input) => Assert.Equal("default", Decide(tool, input).Rule);

    [Theory]
    [InlineData("ReadMcpResourceTool", "{\"server\":\"Acme\",\"uri\":\"acme://item\"}")]
    [InlineData("ListMcpResourcesTool", "{\"server\":\"Acme\"}")]
    public void Resource_tool_names_its_server(string tool, string input)
    {
        var request = new ToolRequest("s1", tool, JsonDocument.Parse(input).RootElement.Clone(), _world.Work);

        Assert.Equal(new McpToolName("acme", ""), ToolInspector.Inspect(request).Mcp);
    }

    private GuardDecision Decide(string tool, string input) =>
        GuardPolicy.Decide(new ToolRequest("s1", tool, JsonDocument.Parse(input).RootElement.Clone(), _world.Work), _world.Scope());
}
