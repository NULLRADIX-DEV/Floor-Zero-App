using FloorZero.Engine.GitHub;
using static FloorZero.Tests.Support.GhAnswers;

namespace FloorZero.Tests.Engine;

public sealed class BranchRulesReaderTests
{
    private const string Url = "\"url\": \"https://example.org/protection\"";

    private static string Checks(string entry, bool strict = false) => $$"""
        [ { "type": "required_status_checks",
            "parameters": { "strict_required_status_checks_policy": {{(strict ? "true" : "false")}}, "required_status_checks": [ {{entry}} ] } } ]
        """;

    [Fact]
    public void Required_checks_of_rules_and_protection_are_read()
    {
        Assert.Equal([new("build", false), new("test", false)], BranchRulesReader.FromRules(Rules("build", "test"))!.Checks);
        Assert.Equal([new("build", false)], BranchRulesReader.FromProtection(Protection("build"))!.Checks);
        Assert.Empty(BranchRulesReader.FromRules("[]")!.Checks);
    }

    [Theory]
    [InlineData("pull_request")]
    [InlineData("deletion")]
    [InlineData("non_fast_forward")]
    [InlineData("creation")]
    public void Allowed_rule_asks_for_no_check(string type) =>
        Assert.Empty(BranchRulesReader.FromRules($$"""[ { "type": "{{type}}" } ]""")!.Checks);

    [Theory]
    [InlineData("workflows")]
    [InlineData("code_scanning")]
    [InlineData("code_quality")]
    [InlineData("code_coverage")]
    [InlineData("license_compliance_scanning")]
    [InlineData("required_deployments")]
    [InlineData("merge_queue")]
    [InlineData("update")]
    [InlineData("required_signatures")]
    [InlineData("required_linear_history")]
    [InlineData("file_path_restriction")]
    [InlineData("something_new")]
    public void Every_other_rule_cannot_be_proven(string type) =>
        Assert.Null(BranchRulesReader.FromRules($$"""[ { "type": "deletion" }, { "type": "{{type}}" } ]"""));

    [Theory]
    [InlineData("""[ { "type": "required_status_checks" } ]""")]
    [InlineData("""[ { "type": "required_status_checks", "parameters": {} } ]""")]
    [InlineData("""[ { "type": "pull_request", "parameters": { "required_review_thread_resolution": true } } ]""")]
    [InlineData("""{ "message": "x" }""")]
    public void Rules_that_say_too_little_cannot_be_proven(string json) =>
        Assert.Null(BranchRulesReader.FromRules(json));

    [Fact]
    public void Full_page_of_rules_may_not_be_all_of_them()
    {
        var rules = string.Join(',', Enumerable.Repeat("""{ "type": "deletion" }""", 100));

        Assert.Null(BranchRulesReader.FromRules($"[{rules}]"));
    }

    [Theory]
    [InlineData("lock_branch")]
    [InlineData("required_signatures")]
    [InlineData("required_linear_history")]
    [InlineData("required_conversation_resolution")]
    public void Enabled_protection_setting_cannot_be_proven(string setting)
    {
        Assert.Null(BranchRulesReader.FromProtection($$"""{ {{Url}}, "{{setting}}": { "enabled": true } }"""));
        Assert.NotNull(BranchRulesReader.FromProtection($$"""{ {{Url}}, "{{setting}}": { "enabled": false } }"""));
    }

    [Theory]
    [InlineData("""{ "message": "x" }""")]
    [InlineData("{}")]
    [InlineData("""{ "url": "https://example.org/p", "something_new": {} }""")]
    [InlineData("""{ "url": "https://example.org/p", "restrictions": { "users": [] } }""")]
    [InlineData("""{ "url": "https://example.org/p", "required_status_checks": { "strict": false } }""")]
    public void Protection_that_says_too_little_or_too_much_cannot_be_proven(string json) =>
        Assert.Null(BranchRulesReader.FromProtection(json));

    [Fact]
    public void Up_to_date_demand_is_read()
    {
        Assert.True(BranchRulesReader.FromRules(Checks("""{ "context": "build" }""", strict: true))!.UpToDate);
        Assert.False(BranchRulesReader.FromRules(Checks("""{ "context": "build" }"""))!.UpToDate);
        Assert.True(BranchRulesReader.FromProtection($$"""{ {{Url}}, "required_status_checks": { "strict": true, "contexts": [] } }""")!.UpToDate);
        Assert.False(BranchRulesReader.FromProtection(Protection("build"))!.UpToDate);
    }

    [Fact]
    public void Missing_strict_leaves_it_to_the_comparison()
    {
        Assert.True(BranchRulesReader.FromRules(
            """[ { "type": "required_status_checks", "parameters": { "required_status_checks": [] } } ]""")!.UpToDate);
        Assert.True(BranchRulesReader.FromProtection($$"""{ {{Url}}, "required_status_checks": { "contexts": [] } }""")!.UpToDate);
    }

    [Fact]
    public void Check_bound_to_actions_is_read_as_such()
    {
        var rules = BranchRulesReader.FromRules(Checks("""{ "context": "build", "integration_id": 15368 }"""));
        var protection = BranchRulesReader.FromProtection(
            $$"""{ {{Url}}, "required_status_checks": { "contexts": [ "build" ], "checks": [ { "context": "build", "app_id": 15368 } ] } }""");

        Assert.Equal([new("build", true)], rules!.Checks);
        Assert.Contains(new RequiredCheck("build", true), protection!.Checks);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("-1")]
    public void Check_of_any_app_is_unbound(string app) =>
        Assert.Equal([new("build", false)], BranchRulesReader.FromProtection(
            $$"""{ {{Url}}, "required_status_checks": { "checks": [ { "context": "build", "app_id": {{app}} } ] } }""")!.Checks);

    [Fact]
    public void Check_bound_to_another_app_cannot_be_proven()
    {
        Assert.Null(BranchRulesReader.FromRules(Checks("""{ "context": "build", "integration_id": 7 }""")));
        Assert.Null(BranchRulesReader.FromProtection(
            $$"""{ {{Url}}, "required_status_checks": { "checks": [ { "context": "build", "app_id": 7 } ] } }"""));
    }

    [Fact]
    public void Merge_methods_of_the_rules_are_read()
    {
        const string squash = """{ "type": "pull_request", "parameters": { "allowed_merge_methods": [ "squash", "rebase" ] } }""";
        const string merge = """{ "type": "pull_request", "parameters": { "allowed_merge_methods": [ "merge", "squash" ] } }""";

        Assert.Equal(["squash"], BranchRulesReader.MergeMethods($"[{squash},{merge}]"));
        Assert.Null(BranchRulesReader.MergeMethods("[]"));
        Assert.Null(BranchRulesReader.MergeMethods(Rules("build")));
    }
}
