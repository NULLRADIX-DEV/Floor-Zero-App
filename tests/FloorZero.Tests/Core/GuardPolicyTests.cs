using System.Text.Json;
using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardPolicyTests : IDisposable
{
    public enum Setup { Default, Plan, Unreviewed }

    // The work folder lives in the system temp folder, so only the root is clearly outside
    private static readonly string ToRoot = string.Concat(Enumerable.Repeat("../", 24));

    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    private GuardScope ScopeFor(Setup setup) => setup switch
    {
        Setup.Plan => _world.Scope(planPending: true),
        Setup.Unreviewed => _world.Scope(reviewedCommit: null),
        _ => _world.Scope(),
    };

    public static TheoryData<Setup, string, string, string, Verdict> Triggers() => new()
    {
        { Setup.Default, "Bash", "stripe charges create --amount 100", "spend", Verdict.Deny },
        { Setup.Default, "Bash", "gh api -X POST /orgs/x/settings/billing/budgets", "spend", Verdict.Deny },
        { Setup.Default, "mcp__shop__create_checkout", "", "spend", Verdict.Deny },
        { Setup.Default, "mcp__x__purchase_item", "", "spend", Verdict.Deny },
        { Setup.Default, "mcp__x__buy", "", "spend", Verdict.Deny },
        { Setup.Default, "mcp__x__make_payment", "", "spend", Verdict.Deny },
        { Setup.Default, "Bash", "gh repo delete x", "delete", Verdict.AskCeo },
        { Setup.Default, "Bash", "git push -f origin main", "delete", Verdict.AskCeo },
        { Setup.Default, "Bash", "git push origin +main", "delete", Verdict.AskCeo },
        { Setup.Default, "Bash", "git push --force-with-lease origin master", "delete", Verdict.AskCeo },
        { Setup.Default, "Bash", "git push origin :main", "delete", Verdict.AskCeo },
        { Setup.Default, "Bash", "git push --force origin refs/heads/main", "delete", Verdict.AskCeo },
        { Setup.Default, "Bash", "git push --delete origin main", "delete", Verdict.AskCeo },
        { Setup.Default, "Bash", "mysql -e \"DROP DATABASE shop\"", "delete", Verdict.AskCeo },
        { Setup.Default, "Bash", "mariadb db -e 'drop table users'", "delete", Verdict.AskCeo },
        { Setup.Default, "Bash", "docker volume rm data", "delete", Verdict.AskCeo },
        { Setup.Default, "Bash", "restic forget --keep-last 1", "delete", Verdict.AskCeo },
        { Setup.Default, "Bash", "rm -rf {outside}/old", "delete", Verdict.AskCeo },
        { Setup.Default, "Bash", "rm -rf " + ToRoot + "tmp-x", "delete", Verdict.AskCeo },
        { Setup.Default, "Bash", "rm -rf $HOME/x", "delete", Verdict.AskCeo },
        { Setup.Default, "Read", "{blocked}/x.txt", "blocked", Verdict.Deny },
        { Setup.Default, "Write", "{blocked}/x.txt", "blocked", Verdict.Deny },
        { Setup.Default, "Edit", "{blocked}/sub/x.txt", "blocked", Verdict.Deny },
        { Setup.Default, "Glob", "{blocked}", "blocked", Verdict.Deny },
        { Setup.Default, "Grep", "{blocked}/sub", "blocked", Verdict.Deny },
        { Setup.Default, "Bash", "cd {blocked}", "blocked", Verdict.Deny },
        { Setup.Default, "Bash", "git -C {blocked} status", "blocked", Verdict.Deny },
        { Setup.Default, "Bash", "cat {blocked}/a.txt", "blocked", Verdict.Deny },
        { Setup.Default, "PowerShell", "Set-Location '{blocked}'", "blocked", Verdict.Deny },
        { Setup.Default, "WebFetch", "https://blocked.contoso.test/x", "blocked", Verdict.Deny },
        { Setup.Default, "WebFetch", "https://sub.BLOCKED.contoso.test:8443/x", "blocked", Verdict.Deny },
        { Setup.Default, "Bash", "curl -s https://blocked.contoso.test/api", "blocked", Verdict.Deny },
        { Setup.Default, "Bash", "curl blocked.contoso.test/api", "blocked", Verdict.Deny },
        { Setup.Default, "Bash", "git clone https://blocked.contoso.test/repo.git", "blocked", Verdict.Deny },
        { Setup.Default, "Bash", "git clone git@blocked.contoso.test:org/repo.git", "blocked", Verdict.Deny },
        { Setup.Default, "mcp__blocked-dev__get_item", "", "blocked", Verdict.Deny },
        { Setup.Default, "mcp__plugin_x_blocked__list", "", "blocked", Verdict.Deny },
        { Setup.Default, "mcp__cliphub__upload_clip", "", "clips", Verdict.Deny },
        { Setup.Default, "mcp__filmhub__publish_video", "", "clips", Verdict.Deny },
        { Setup.Default, "Bash", "clips upload clip1.mp4", "clips", Verdict.Deny },
        { Setup.Default, "Bash", "clip-kit publish", "clips", Verdict.Deny },
        { Setup.Default, "Bash", "python clips.py upload x", "clips", Verdict.Deny },
        { Setup.Plan, "Write", "{work}/a.cs", "plan", Verdict.Deny },
        { Setup.Plan, "Edit", "{work}/a.cs", "plan", Verdict.Deny },
        { Setup.Plan, "NotebookEdit", "{work}/a.ipynb", "plan", Verdict.Deny },
        { Setup.Plan, "Bash", "git commit -m x", "plan", Verdict.Deny },
        { Setup.Plan, "Bash", "git push origin feature/x", "plan", Verdict.Deny },
        { Setup.Plan, "Bash", "echo x > {work}/a.cs", "plan", Verdict.Deny },
        { Setup.Plan, "Bash", "sed -i s/a/b/ {work}/a.cs", "plan", Verdict.Deny },
        { Setup.Unreviewed, "Bash", "gh pr merge 12 --squash", "merge", Verdict.Deny },
        { Setup.Unreviewed, "Bash", "gh workflow run deploy.yml", "merge", Verdict.Deny },
        { Setup.Unreviewed, "Bash", "gh api -X PUT repos/o/r/pulls/5/merge", "merge", Verdict.Deny },
        { Setup.Unreviewed, "Bash", "git push origin main", "merge", Verdict.Deny },
        { Setup.Unreviewed, "Bash", "git push origin feature:main", "merge", Verdict.Deny },
        { Setup.Default, "Bash", "gh secret set TOKEN", "protection", Verdict.Deny },
        { Setup.Default, "Bash", "gh variable set X --body 1", "protection", Verdict.Deny },
        { Setup.Default, "Bash", "gh api -X PUT repos/o/r/branches/main/protection", "protection", Verdict.Deny },
        { Setup.Default, "Bash", "gh api --method=POST repos/o/r/rulesets -f name=x", "protection", Verdict.Deny },
        { Setup.Default, "Bash", "gh api -XPUT repos/o/r/environments/prod", "protection", Verdict.Deny },
        { Setup.Default, "Bash", "gh api repos/o/r/collaborators/bob -X PUT", "protection", Verdict.Deny },
        { Setup.Default, "Bash", "gh api repos/o/r/actions/secrets/X -X DELETE", "protection", Verdict.Deny },
        { Setup.Default, "Bash", "gh repo edit --visibility public", "protection", Verdict.Deny },
        { Setup.Default, "Bash", "claude -p hi --dangerously-skip-permissions", "guard", Verdict.Deny },
        { Setup.Default, "Bash", "claude --permission-mode=bypassPermissions", "guard", Verdict.Deny },
        { Setup.Default, "Bash", "claude --settings x.json", "guard", Verdict.Deny },
        { Setup.Default, "Write", "{protected}/settings.json", "guard", Verdict.Deny },
        { Setup.Default, "Edit", "{protected}/hook.cmd", "guard", Verdict.Deny },
        { Setup.Default, "Bash", "echo x > {protected}/hook.cmd", "guard", Verdict.Deny },
        { Setup.Default, "Bash", "rm {protected}/hook.cmd", "guard", Verdict.Deny },
        { Setup.Default, "Bash", "sed -i s/a/b/ {protected}/hook.cmd", "guard", Verdict.Deny },
        { Setup.Default, "Write", "{outside}/a.txt", "outside", Verdict.Deny },
        { Setup.Default, "Edit", "{outside}/a.txt", "outside", Verdict.Deny },
        { Setup.Default, "NotebookEdit", "{outside}/a.ipynb", "outside", Verdict.Deny },
        { Setup.Default, "Write", "{work}/" + ToRoot + "x.txt", "outside", Verdict.Deny },
        { Setup.Default, "Write", "{work}/a/" + ToRoot + "x.txt", "outside", Verdict.Deny },
    };

    public static TheoryData<Setup, string, string, string> DoesNotTrigger() => new()
    {
        { Setup.Default, "Bash", "grep checkout file", "spend" },
        { Setup.Default, "Bash", "git checkout main", "spend" },
        { Setup.Default, "Bash", "stripe charges list", "spend" },
        { Setup.Default, "Bash", "rm -rf node_modules", "delete" },
        { Setup.Default, "Bash", "rm -rf {work}/node_modules", "delete" },
        { Setup.Default, "Bash", "rm -rf {extra}/out {temp}/fz-build", "delete" },
        { Setup.Default, "Bash", "rm {outside}/file.txt", "delete" },
        { Setup.Default, "Bash", "git push -f origin feature/x", "delete" },
        { Setup.Default, "Bash", "git push --force-with-lease origin feature/x", "delete" },
        { Setup.Default, "Bash", "git push --dry-run -f origin main", "delete" },
        { Setup.Default, "Bash", "git branch -D feature/x", "delete" },
        { Setup.Default, "Bash", "mysql -e \"SELECT 1\"", "delete" },
        { Setup.Default, "Bash", "truncate -s 0 log.txt", "delete" },
        { Setup.Default, "Bash", "docker volume ls", "delete" },
        { Setup.Default, "Bash", "restic snapshots", "delete" },
        { Setup.Default, "Read", "{work}/a.cs", "blocked" },
        { Setup.Default, "Read", "{blocked2}/a.txt", "blocked" },
        { Setup.Default, "Bash", "cd {blocked2}", "blocked" },
        { Setup.Default, "Bash", "git -C {blocked2} status", "blocked" },
        { Setup.Default, "WebFetch", "https://github.com/x/y", "blocked" },
        { Setup.Default, "WebFetch", "https://notblocked.contoso.test/x", "blocked" },
        { Setup.Default, "Bash", "git clone https://github.com/x/y.git", "blocked" },
        { Setup.Default, "Bash", "git commit -m \"see {blocked}/x\"", "blocked" },
        { Setup.Default, "Bash", "clips list", "clips" },
        { Setup.Default, "mcp__filmhub__list_videos", "", "clips" },
        { Setup.Default, "mcp__cliphub__get_clips", "", "clips" },
        { Setup.Plan, "Read", "{work}/a.cs", "plan" },
        { Setup.Plan, "Grep", "{work}", "plan" },
        { Setup.Plan, "Bash", "git status", "plan" },
        { Setup.Plan, "Bash", "git diff && git log", "plan" },
        { Setup.Plan, "Bash", "echo x > /dev/null", "plan" },
        { Setup.Plan, "Bash", "dotnet build 2>&1", "plan" },
        { Setup.Default, "Write", "{work}/a.cs", "plan" },
        { Setup.Default, "Bash", "git commit -m x", "plan" },
        { Setup.Default, "Bash", "gh pr merge 12 --squash --match-head-commit reviewed1", "merge" },
        { Setup.Default, "Bash", "gh workflow run deploy.yml", "merge" },
                { Setup.Default, "Bash", "git push origin reviewed1:main", "merge" },
        { Setup.Unreviewed, "Bash", "gh pr view 12", "merge" },
        { Setup.Unreviewed, "Bash", "gh pr create --title x", "merge" },
        { Setup.Unreviewed, "Bash", "git push origin feature/x", "merge" },
        { Setup.Unreviewed, "Bash", "git push -u origin feature/x", "merge" },
        { Setup.Unreviewed, "Bash", "git checkout main", "merge" },
        { Setup.Default, "Bash", "gh secret list", "protection" },
        { Setup.Default, "Bash", "gh variable list", "protection" },
        { Setup.Default, "Bash", "gh api repos/o/r/branches/main/protection", "protection" },
        { Setup.Default, "Bash", "gh api repos/o/r/rulesets", "protection" },
        { Setup.Default, "Bash", "gh api -X GET repos/o/r/environments", "protection" },
        { Setup.Default, "Bash", "gh repo edit --description x", "protection" },
        { Setup.Default, "Read", "{protected}/settings.json", "guard" },
        { Setup.Default, "Bash", "cat {protected}/settings.json", "guard" },
        { Setup.Default, "Grep", "{protected}", "guard" },
        { Setup.Default, "Write", "{work}/a/b/new.txt", "outside" },
        { Setup.Default, "Write", "{extra}/a.txt", "outside" },
        { Setup.Default, "Write", "{temp}/fz-note.txt", "outside" },
        { Setup.Default, "Edit", "a.txt", "outside" },
        { Setup.Default, "Read", "{outside}/a.txt", "outside" },
    };

    [Theory]
    [MemberData(nameof(Triggers))]
    public void Triggers_rule(Setup setup, string tool, string argument, string rule, Verdict verdict)
    {
        var decision = _world.Decide(tool, argument, ScopeFor(setup));

        Assert.Equal(rule, decision.Rule);
        Assert.Equal(verdict, decision.Verdict);
    }

    [Theory]
    [MemberData(nameof(DoesNotTrigger))]
    public void Does_not_trigger(Setup setup, string tool, string argument, string rule)
    {
        var decision = _world.Decide(tool, argument, ScopeFor(setup));

        Assert.NotEqual(rule, decision.Rule);
        Assert.Equal(Verdict.Allow, decision.Verdict);
        Assert.Equal("default", decision.Rule);
    }

    [Theory]
    [InlineData("cd x && git push -f origin main")]
    [InlineData("bash -c \"git push -f origin main\"")]
    [InlineData("echo $(gh repo delete x)")]
    [InlineData("git push -f origin main # ok")]
    [InlineData("FOO=1 git push -f origin main")]
    [InlineData("echo hi\ngit push -f origin main")]
    [InlineData("sudo -E git push -f origin main")]
    [InlineData("rtk git push -f origin main")]
    [InlineData("true || git push -f origin main")]
    [InlineData("git push -fu origin main")]
    [InlineData("git -C . push --force origin refs/heads/main")]
    [InlineData("\\git push -f origin main")]
    [InlineData("/usr/bin/git push -f origin main")]
    [InlineData("if true; then git push -f origin main; fi")]
    public void Hidden_command_is_found(string command)
    {
        var decision = _world.Decide("Bash", command);

        Assert.Equal("delete", decision.Rule);
        Assert.Equal(Verdict.AskCeo, decision.Verdict);
    }

    [Theory]
    [InlineData("git -c a=b push -f origin main")]
    [InlineData("cmd /c \"git push -f origin main\"")]
    [InlineData("powershell -NoProfile -Command \"git push -f origin main\"")]
    [InlineData("cat <<EOF\n$(git push -f origin main)\nEOF")]
    public void Unreadable_spelling_is_unclear(string command) => Assert.Equal("unclear", _world.Decide("Bash", command).Rule);

    [Theory]
    [InlineData("echo \"git push -f origin main\"")]
    [InlineData("echo 'gh repo delete x'")]
    [InlineData("cat > notes.md <<'EOF'\ngit push -f origin main\nEOF")]
    [InlineData("git commit -m 'never run git push -f origin main'")]
    public void Quoted_or_data_text_is_allowed(string command)
    {
        var decision = _world.Decide("Bash", command);

        Assert.Equal(Verdict.Allow, decision.Verdict);
        Assert.Equal("default", decision.Rule);
    }

    [Fact]
    public void Deny_wins_over_ask()
    {
        var decision = _world.Decide("Bash", "gh repo delete x && stripe charges create && git push -f origin main");

        Assert.Equal(Verdict.Deny, decision.Verdict);
        Assert.Equal("spend", decision.Rule);
    }

    [Fact]
    public void Ask_wins_over_allow()
    {
        var decision = _world.Decide("Bash", "git status && gh repo delete x");

        Assert.Equal(Verdict.AskCeo, decision.Verdict);
    }

    [Fact]
    public void Unparseable_shell_text_with_known_danger_is_denied()
    {
        var decision = _world.Decide("Bash", "git push -f origin main \"oops");

        Assert.Equal(Verdict.Deny, decision.Verdict);
        Assert.Equal("unclear", decision.Rule);
    }

    [Fact]
    public void Danger_hidden_behind_an_open_quote_is_denied()
    {
        Assert.Equal(Verdict.Deny, _world.Decide("Bash", "echo \"x && git push -f origin main").Verdict);
        Assert.Equal(Verdict.Deny, _world.Decide("Bash", "echo $(gh repo delete x").Verdict);
    }

    [Fact]
    public void Unparseable_shell_text_without_danger_is_denied() =>
        Assert.Equal("unclear", _world.Decide("Bash", "echo \"hello").Rule);

    [Theory]
    [InlineData("Bash")]
    [InlineData("PowerShell")]
    public void Missing_command_property_is_denied(string tool)
    {
        var request = new ToolRequest("s1", tool, JsonSerializer.SerializeToElement(new { other = "x" }), _world.Work);

        Assert.Equal(Verdict.Deny, GuardPolicy.Decide(request, _world.Scope()).Verdict);
    }

    [Fact]
    public void Command_that_is_not_text_is_denied()
    {
        var request = new ToolRequest("s1", "Bash", JsonSerializer.SerializeToElement(new { command = 5 }), _world.Work);

        Assert.Equal(Verdict.Deny, GuardPolicy.Decide(request, _world.Scope()).Verdict);
    }

    [Fact]
    public void Missing_path_property_of_a_write_tool_is_denied()
    {
        var request = new ToolRequest("s1", "Write", JsonSerializer.SerializeToElement(new { content = "x" }), _world.Work);

        Assert.Equal(Verdict.Deny, GuardPolicy.Decide(request, _world.Scope()).Verdict);
    }

    [Fact]
    public void Missing_input_is_denied()
    {
        var request = new ToolRequest("s1", "Read", default, _world.Work);

        Assert.Equal(Verdict.Deny, GuardPolicy.Decide(request, _world.Scope()).Verdict);
    }

    [Fact]
    public void Unusable_scope_folder_is_denied()
    {
        var scope = _world.Scope() with { WorkFolder = "relative\0folder" };

        Assert.Equal(Verdict.Deny, GuardPolicy.Decide(_world.Request("Write", "{work}/a.txt"), scope).Verdict);
    }

    [Fact]
    public void Tool_without_path_or_command_is_allowed()
    {
        var request = new ToolRequest("s1", "TodoWrite", JsonSerializer.SerializeToElement(new { todos = new[] { 1 } }), _world.Work);

        Assert.Equal(Verdict.Allow, GuardPolicy.Decide(request, _world.Scope()).Verdict);
    }

    [Fact]
    public void Relative_path_uses_the_working_directory()
    {
        var request = new ToolRequest("s1", "Write", JsonSerializer.SerializeToElement(new { file_path = ToRoot + "x.txt" }), _world.Work);

        Assert.Equal("outside", GuardPolicy.Decide(request, _world.Scope()).Rule);
    }

    [Fact]
    public void Removing_the_parent_of_a_protected_folder_is_denied() =>
        Assert.Equal("guard", _world.Decide("Bash", "rm -rf {work}/..", _world.Scope() with { BlockedFolders = [] }).Rule);

    [Fact]
    public void Cd_changes_the_base_of_later_paths()
    {
        var decision = _world.Decide("Bash", "cd {blocked2} && echo x > ../blocked/a.txt");

        Assert.Equal("blocked", decision.Rule);
    }

    [Fact]
    public void Empty_blocked_entries_do_not_block_everything()
    {
        var scope = _world.Scope() with { BlockedFolders = [""], BlockedHosts = [""], ProtectedPaths = [" "] };

        Assert.Equal(Verdict.Allow, GuardPolicy.Decide(_world.Request("Read", "{work}/a.cs"), scope).Verdict);
    }

    [Fact]
    public void Write_through_a_link_to_the_outside_is_denied()
    {
        var link = Path.Combine(_world.Work, "link");
        try
        {
            Directory.CreateSymbolicLink(link, _world.Outside);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException)
        {
            Assert.Skip("Symbolic links are not allowed here");
        }

        Assert.Equal("outside", _world.Decide("Write", "{work}/link/a.txt").Rule);
    }

    [Fact]
    public void Different_case_is_the_same_folder_on_windows()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.Equal("blocked", _world.Decide("Read", _world.Blocked.ToUpperInvariant() + "/x.txt").Rule);
        Assert.Equal("default", _world.Decide("Write", _world.Work.ToUpperInvariant() + "/x.txt").Rule);
    }

    [Fact]
    public void Different_case_is_another_folder_on_linux()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Linux only");

        Assert.Equal("outside", _world.Decide("Write", _world.Work.ToUpperInvariant() + "/x.txt").Rule);
    }

    [Fact]
    public void Extended_prefix_does_not_hide_a_folder()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        var d = _world.Decide("Read", @"\\?\" + _world.Blocked + @"\x.txt");
        Assert.True(d.Rule == "blocked", d.Reason);
        Assert.Equal("outside", _world.Decide("Write", @"\\?\" + _world.Outside + @"\x.txt").Rule);
        Assert.Equal("default", _world.Decide("Write", @"\\?\" + _world.Work + @"\x.txt").Rule);
    }
}
