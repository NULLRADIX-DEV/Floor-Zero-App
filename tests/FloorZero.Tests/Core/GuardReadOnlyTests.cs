using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardReadOnlyTests : IDisposable
{
    private const string Text = "In dieser Rolle änderst du nichts am Code. Melde den Befund mit report oder gib die Arbeit weiter.";

    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("Write", "{work}/a.cs")]
    [InlineData("Edit", "{work}/a.cs")]
    [InlineData("MultiEdit", "{extra}/a.cs")]
    [InlineData("NotebookEdit", "{work}/a.ipynb")]
    [InlineData("Write", "{outside}/a.cs")]
    [InlineData("Bash", "echo x > a.txt")]
    [InlineData("Bash", "cp {temp}a.txt src/a.txt")]
    [InlineData("Bash", "git commit -m x")]
    [InlineData("Bash", "git push origin feature/x")]
    [InlineData("Bash", "git cherry-pick abc")]
    [InlineData("mcp__shell__run", """{"command":"git","args":["commit","-m","x"]}""")]
    [InlineData("Bash", "git reset --hard HEAD~1")]
    [InlineData("Bash", "git checkout -- .")]
    [InlineData("Bash", "git checkout HEAD~1 -- src/a.cs")]
    [InlineData("Bash", "git restore src/a.cs")]
    [InlineData("Bash", "git switch main")]
    [InlineData("Bash", "git rm src/a.cs")]
    [InlineData("Bash", "git mv a b")]
    [InlineData("Bash", "git pull")]
    [InlineData("Bash", "git diff --output=src/a.cs")]
    [InlineData("Bash", "git update-ref refs/heads/x HEAD")]
    [InlineData("Bash", "git branch -f x HEAD")]
    [InlineData("Bash", "git branch -D x")]
    [InlineData("Bash", "git fetch origin +main:feature/x")]
    [InlineData("Bash", "git stash drop")]
    [InlineData("Bash", "git worktree remove ../x")]
    [InlineData("Bash", "git -C ../other reset --hard")]
    [InlineData("Bash", "git add .")]
    [InlineData("Bash", "git tag v1")]
    [InlineData("Bash", "git config user.name x")]
    [InlineData("Bash", "git clone https://example.org/a/b")]
    [InlineData("Bash", "git fetch origin $REF")]
    [InlineData("Bash", "gh pr close 1")]
    [InlineData("Bash", "gh pr edit 1 --base main")]
    [InlineData("Bash", "gh pr ready 1")]
    [InlineData("Bash", "gh pr update-branch 1")]
    [InlineData("Bash", "gh pr create --fill")]
    [InlineData("Bash", "gh pr checkout 1")]
    [InlineData("Bash", "gh pr review 1 --approve")]
    [InlineData("Bash", "gh pr comment 1 --body list")]
    [InlineData("Bash", "gh repo edit --default-branch x")]
    [InlineData("Bash", "gh release delete v1")]
    [InlineData("Bash", "gh release download v1")]
    [InlineData("Bash", "gh repo clone o/r")]
    [InlineData("Bash", "gh api -X PUT repos/o/r/contents/a.cs -f branch=feature/x")]
    [InlineData("Bash", "gh api -X PATCH repos/o/r/git/refs/heads/feature/x -f sha=1")]
    [InlineData("Bash", "gh api -X DELETE repos/o/r/git/refs/heads/feature/x")]
    [InlineData("Bash", "gh api -X PATCH repos/o/r/pulls/1 -f title=x")]
    [InlineData("Bash", "echo x > ../other/a.cs")]
    [InlineData("Bash", "rm ../other/a.cs")]
    [InlineData("Bash", "sed -i s/a/b/ ../other/a.cs")]
    [InlineData("Bash", "cp src/a.cs ../other/")]
    [InlineData("Bash", "find . -name x -delete")]
    [InlineData("Bash", "find ../other -delete")]
    [InlineData("Bash", "rm -rf \"$DIR\"")]
    [InlineData("Bash", "git branch x")]
    [InlineData("Bash", "git branch x HEAD")]
    [InlineData("Bash", "git branch -m a b")]
    [InlineData("Bash", "git branch --set-upstream-to=origin/x")]
    [InlineData("Bash", "git branch --unset-upstream")]
    [InlineData("Bash", "git remote add a https://example.org/a/b")]
    [InlineData("Bash", "git remote set-url origin https://example.org/a/b")]
    [InlineData("Bash", "git remote prune origin")]
    [InlineData("Bash", "git worktree add ../x")]
    [InlineData("Bash", "git stash")]
    [InlineData("Bash", "git stash pop")]
    [InlineData("Bash", "git reflog expire --all")]
    [InlineData("Bash", "git reflog delete HEAD@{0}")]
    [InlineData("Bash", "git tag -d v1")]
    [InlineData("Bash", "git tag -a v1 -m x")]
    [InlineData("Bash", "git fetch --stdin origin")]
    [InlineData("Bash", "gh pr -R o/r close 1")]
    [InlineData("Bash", "gh pr -R view close 1")]
    public void Read_only_role_cannot_write(string tool, string argument)
    {
        var decision = Decide(tool, argument);

        Assert.Equal((Verdict.Deny, "readonly", Text), (decision.Verdict, decision.Rule, decision.Reason));
    }

    [Theory]
    [InlineData("Bash", "dotnet build")]
    [InlineData("Bash", "dotnet test --filter Name")]
    [InlineData("Bash", "git status && git diff && git log --oneline")]
    [InlineData("Bash", "cat src/a.cs")]
    [InlineData("Bash", "gh pr diff 1")]
    [InlineData("Read", "{work}/a.cs")]
    [InlineData("Grep", "{work}")]
    [InlineData("Bash", "git fetch origin")]
    [InlineData("Bash", "git fetch --prune origin")]
    [InlineData("Bash", "git grep -n x")]
    [InlineData("Bash", "git ls-remote origin")]
    [InlineData("Bash", "git for-each-ref")]
    [InlineData("Bash", "git show HEAD:src/a.cs")]
    [InlineData("Bash", "git -C ../other log")]
    [InlineData("Bash", "git --version")]
    [InlineData("Bash", "gh pr checks 1")]
    [InlineData("Bash", "gh run view 1 --log")]
    [InlineData("Bash", "gh pr view 1")]
    [InlineData("Bash", "gh pr list")]
    [InlineData("Bash", "gh pr status")]
    [InlineData("Bash", "gh repo view o/r")]
    [InlineData("Bash", "gh search code x")]
    [InlineData("Bash", "gh run watch 1")]
    [InlineData("Bash", "gh auth status")]
    [InlineData("Bash", "gh --version")]
    [InlineData("Bash", "gh api repos/o/r/pulls/1")]
    [InlineData("Bash", "gh api -X GET search/code -f q=x")]
    [InlineData("Bash", "gh api graphql -f query='query { viewer { login } }'")]
    [InlineData("Bash", "dotnet clean")]
    [InlineData("Bash", "npm run build")]
    [InlineData("Bash", "grep -rn x src > {temp}found.txt")]
    [InlineData("Bash", "git diff > /dev/null")]
    [InlineData("Bash", "git branch --show-current")]
    [InlineData("Bash", "git branch")]
    [InlineData("Bash", "git branch -a")]
    [InlineData("Bash", "git branch -avv")]
    [InlineData("Bash", "git branch --contains HEAD")]
    [InlineData("Bash", "git branch --list \"feature/*\"")]
    [InlineData("Bash", "git branch --merged main")]
    [InlineData("Bash", "git branch --format \"%(refname)\" --sort=-committerdate")]
    [InlineData("Bash", "git remote")]
    [InlineData("Bash", "git remote -v")]
    [InlineData("Bash", "git remote show origin")]
    [InlineData("Bash", "git remote get-url origin")]
    [InlineData("Bash", "git worktree list")]
    [InlineData("Bash", "git stash list")]
    [InlineData("Bash", "git stash show -p")]
    [InlineData("Bash", "git reflog")]
    [InlineData("Bash", "git reflog show main")]
    [InlineData("Bash", "git count-objects -v")]
    [InlineData("Bash", "git tag")]
    [InlineData("Bash", "git tag -l \"v*\"")]
    [InlineData("Bash", "git tag --contains HEAD")]
    [InlineData("Bash", "git tag --points-at HEAD")]
    [InlineData("Bash", "git config --get user.name")]
    [InlineData("Bash", "git config --list")]
    [InlineData("Bash", "git config get user.name")]
    [InlineData("Bash", "git status && git branch --show-current && git log")]
    [InlineData("Bash", "gh pr -R o/r view 1")]
    [InlineData("Bash", "gh pr --repo=o/r list")]
    public void Read_only_role_can_build_and_read(string tool, string argument) => Assert.Equal("default", Decide(tool, argument).Rule);

    [Theory]
    [InlineData("Write", "{temp}note.md")]
    [InlineData("Edit", "{temp}note.md")]
    [InlineData("Bash", "echo x > {temp}note.md")]
    [InlineData("Bash", "mkdir -p {temp}x && cp src/a.cs {temp}x/")]
    public void Read_only_role_can_write_in_temp(string tool, string argument) => Assert.Equal("default", Decide(tool, argument).Rule);

    [Theory]
    [InlineData("Set-Content -Path a.cs -Value x")]
    [InlineData("Set-Content -Path ..\\other\\a.cs -Value x")]
    [InlineData("git reset --hard")]
    [InlineData("gh pr close 1")]
    public void Read_only_role_cannot_write_from_powershell(string command)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.Equal("readonly", Decide("PowerShell", command).Rule);
    }

    [Theory]
    [InlineData("mcp__files__write_file")]
    [InlineData("mcp__files__edit_file")]
    [InlineData("mcp__files__move_file")]
    [InlineData("mcp__forge__create_or_update_file")]
    [InlineData("mcp__forge__push_files")]
    [InlineData("mcp__forge__delete_file")]
    [InlineData("mcp__forge__update_pull_request")]
    [InlineData("mcp__forge__create_branch")]
    [InlineData("mcp__forge__createIssue")]
    [InlineData("mcp__forge__issue_comment")]
    [InlineData("mcp__forge__get_and_delete")]
    [InlineData("mcp__shell__run")]
    [InlineData("mcp__forge__find_and_replace")]
    [InlineData("mcp__forge__search_and_replace")]
    [InlineData("mcp__forge__read_and_execute")]
    [InlineData("mcp__forge__execute_query")]
    [InlineData("mcp__forge__get_or_insert")]
    [InlineData("mcp__forge__fetch_and_apply")]
    [InlineData("mcp__forge__search_and_send")]
    [InlineData("mcp__forge__send_view_request")]
    [InlineData("mcp__forge__reply_to_view")]
    [InlineData("mcp__forge__post_list_item")]
    [InlineData("mcp__forge__upload_get_url")]
    [InlineData("mcp__forge__trigger_list")]
    [InlineData("mcp__forge__rename_view")]
    [InlineData("mcp__forge__archive_list")]
    [InlineData("mcp__forge__run_query")]
    [InlineData("mcp__forge__set_view")]
    [InlineData("mcp__forge__list_and_upsert")]
    [InlineData("mcp__forge__get_and_approve")]
    public void Read_only_role_cannot_call_a_changing_tool_of_another_server(string tool) =>
        Assert.Equal("readonly", Decide(tool, "{\"id\":1}").Rule);

    [Theory]
    [InlineData("mcp__forge__get_issue")]
    [InlineData("mcp__forge__list_commits")]
    [InlineData("mcp__forge__search_code")]
    [InlineData("mcp__forge__pull_request_read")]
    [InlineData("mcp__forge__getFileContents")]
    [InlineData("mcp__docs__query")]
    [InlineData("mcp__floorzero__report")]
    [InlineData("mcp__floorzero__create_task")]
    [InlineData("mcp__forge__get_workflow_run")]
    [InlineData("mcp__forge__get_check_run")]
    [InlineData("mcp__forge__list_runs")]
    [InlineData("mcp__forge__get_change_set")]
    [InlineData("mcp__forge__microsoft_docs_search")]
    public void Read_only_role_can_call_reading_tools(string tool) => Assert.Equal("default", Decide(tool, "{\"id\":1}").Rule);

    [Fact]
    public void Read_only_role_cannot_write_in_a_work_folder_below_temp()
    {
        var work = Path.Combine(_world.Temp, "fz-work");
        var scope = _world.Scope() with { WorkFolder = work, ReadOnly = true };

        Assert.Equal("readonly", _world.Decide("Write", Path.Combine(work, "a.cs"), scope).Rule);
    }

    [Theory]
    [InlineData("Write", "{work}/a.cs")]
    [InlineData("Write", "{temp}note.md")]
    [InlineData("Bash", "git commit -m x")]
    public void A_pending_plan_answers_before_the_role(string tool, string argument) =>
        Assert.Equal("plan", _world.Decide(tool, argument, _world.Scope(planPending: true) with { ReadOnly = true }).Rule);

    private GuardDecision Decide(string tool, string argument) => _world.Decide(tool, argument, _world.Scope() with { ReadOnly = true });
}
