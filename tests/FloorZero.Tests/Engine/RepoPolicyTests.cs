using FloorZero.Engine;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class RepoPolicyTests : IDisposable
{
    private static readonly string[] Owners = ["octo"];

    private readonly TempFolder _temp = new();
    private readonly OwnGitConfig _config = new();

    public void Dispose()
    {
        _config.Dispose();
        _temp.Dispose();
    }

    private Task<RepoVerdict> CheckPolicyAsync(string folder, IReadOnlyList<string> owners,
        IReadOnlyList<string> released, IReadOnlyList<string> blocked, CancellationToken ct) =>
        RepoPolicy.CheckAsync(folder, owners, released, blocked, ct, _config.Variables);

    [Theory]
    [InlineData("https://github.com/octo/widget.git")]
    [InlineData("git@github.com:octo/widget.git")]
    [InlineData("ssh://git@github.com/octo/widget")]
    [InlineData("https://github.com/Octo/Widget")]
    public async Task Github_over_https_and_ssh_is_allowed(string url)
    {
        var verdict = await CheckAsync(url);

        Assert.True(verdict.Allowed, verdict.Reason);
    }

    [Theory]
    [InlineData("https://github.com/stranger/widget")]
    [InlineData("https://gitlab.com/octo/widget")]
    [InlineData("https://github.com.evil.example/octo/widget")]
    [InlineData("https://github.com@evil.example/octo/widget")]
    [InlineData("https://evil.example/github.com/octo/widget")]
    [InlineData("https://github.com/octo/widget/extra")]
    [InlineData("http://github.com/octo/widget")]
    [InlineData("ext::sh -c evil")]
    [InlineData("file:///tmp/other")]
    [InlineData("../other")]
    [InlineData("ssh://github.com/octo/x@[evil.example]/")]
    [InlineData("git@github.com:octo/x@[evil.example]:repo")]
    [InlineData("ssh://x@[evil.example]@github.com/octo/w")]
    [InlineData("[evil.example]@github.com:octo/w")]
    public async Task Everything_else_is_blocked(string url)
    {
        var verdict = await CheckAsync(url);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Second_remote_outside_is_blocked()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        await _config.RunAsync(repo, "remote", "add", "upstream", "https://gitlab.com/other/widget");

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], TestContext.Current.CancellationToken);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Push_url_is_judged_too()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        await _config.RunAsync(repo, "remote", "set-url", "--push", "origin", "https://evil.example/octo/widget");

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], TestContext.Current.CancellationToken);

        Assert.False(verdict.Allowed);
    }

    [Theory]
    [InlineData("insteadOf")]
    [InlineData("pushInsteadOf")]
    public async Task Rewrites_are_judged_by_the_result(string key)
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        await _config.RunAsync(repo, "config", $"url.https://evil.example/.{key}", "https://github.com/");

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], TestContext.Current.CancellationToken);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Branch_remote_that_is_a_url_is_judged_too()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        await _config.RunAsync(repo, "config", "branch.main.pushremote", "https://evil.example/octo/widget");

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], TestContext.Current.CancellationToken);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Block_list_beats_release()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");

        var verdict = await CheckPolicyAsync(repo, Owners, ["github.com/octo/widget"], ["github.com/octo"], TestContext.Current.CancellationToken);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Blocked_host_blocks_all_its_repos()
    {
        var repo = await CreateRepoAsync("https://git.corp.example/team/app");

        var verdict = await CheckPolicyAsync(repo, Owners, ["git.corp.example/team/app"], ["git.corp.example"], TestContext.Current.CancellationToken);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Individually_released_repo_is_allowed()
    {
        var repo = await CreateRepoAsync("https://git.corp.example/team/app");

        var verdict = await CheckPolicyAsync(repo, Owners, ["git.corp.example/team/app"], [], TestContext.Current.CancellationToken);

        Assert.True(verdict.Allowed, verdict.Reason);
    }

    [Fact]
    public async Task Release_matches_whole_path_segments_only()
    {
        var repo = await CreateRepoAsync("https://git.corp.example/team/app-secret");

        var verdict = await CheckPolicyAsync(repo, Owners, ["git.corp.example/team/app"], [], TestContext.Current.CancellationToken);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Repo_without_remote_is_blocked()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], TestContext.Current.CancellationToken);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Folder_that_is_no_repo_is_blocked()
    {
        var verdict = await CheckPolicyAsync(_temp.Path, Owners, [], [], TestContext.Current.CancellationToken);

        Assert.False(verdict.Allowed);
    }

    private async Task<RepoVerdict> CheckAsync(string url)
    {
        var repo = await CreateRepoAsync(url);
        return await CheckPolicyAsync(repo, Owners, [], [], TestContext.Current.CancellationToken);
    }

    private async Task<string> CreateRepoAsync(string url)
    {
        var repo = await _config.CreateRepoAsync(_temp.Path, $"repo-{Guid.NewGuid():N}");
        await _config.RunAsync(repo, "remote", "add", "origin", url);
        return repo;
    }

    [Fact]
    public async Task Reason_never_contains_a_token()
    {
        var verdict = await CheckAsync("oauth2:SECRETTOKEN@github.com/octo/w");

        Assert.False(verdict.Allowed);
        Assert.DoesNotContain("secrettoken", verdict.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Branch_remote_is_judged_after_rewrite()
    {
        var repo = await CreateRepoAsync("https://git.corp.example/team/app");
        await _config.RunAsync(repo, "config", "url.https://evil.example/octo/.insteadOf", "https://github.com/octo/");
        await _config.RunAsync(repo, "config", "branch.main.remote", "https://github.com/octo/widget");

        var verdict = await CheckPolicyAsync(repo, Owners, ["git.corp.example/team/app"], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Theory]
    [InlineData("remotes")]
    [InlineData("branches")]
    public async Task Legacy_remote_files_are_blocked(string folderName)
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        var legacy = Path.Combine(repo, ".git", folderName);
        Directory.CreateDirectory(legacy);
        await File.WriteAllTextAsync(Path.Combine(legacy, "old"), "URL: https://evil.example/x/y\n", TestContext.Current.CancellationToken);

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Theory]
    [InlineData("submodule.sub.url")]
    [InlineData("lfs.url")]
    [InlineData("remote.origin.lfsurl")]
    public async Task Extra_urls_in_the_config_are_judged(string key)
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        await _config.RunAsync(repo, "config", key, "https://evil.example/x/y");

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Theory]
    [InlineData(".gitmodules", "[submodule \"sub\"]\n\tpath = sub\n\turl = https://evil.example/x/y\n")]
    [InlineData(".lfsconfig", "[lfs]\n\turl = https://evil.example/x/y\n")]
    public async Task Extra_urls_in_files_are_judged(string file, string content)
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        await File.WriteAllTextAsync(Path.Combine(repo, file), content, TestContext.Current.CancellationToken);

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Theory]
    [InlineData("../other", true)]
    [InlineData("./deeper", false)]
    [InlineData("../../stranger/x", false)]
    public async Task Relative_submodule_urls_resolve_against_the_remote(string url, bool allowed)
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        await _config.RunAsync(repo, "config", "submodule.sub.url", url);

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], CancellationToken.None);

        Assert.Equal(allowed, verdict.Allowed);
    }

    [Fact]
    public async Task Foreign_submodule_needs_its_own_release()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        await _config.RunAsync(repo, "config", "submodule.sub.url", "https://git.corp.example/team/lib");

        var without = await CheckPolicyAsync(repo, Owners, [], [], CancellationToken.None);
        var with = await CheckPolicyAsync(repo, Owners, ["git.corp.example/team/lib"], [], CancellationToken.None);

        Assert.False(without.Allowed);
        Assert.True(with.Allowed, with.Reason);
    }

    [Theory]
    [InlineData("https://github.com/octo/secret")]
    [InlineData("github.com/octo/secret.git")]
    [InlineData("git@github.com:octo/secret.git")]
    [InlineData("octo/secret")]
    [InlineData("GitHub.com/Octo")]
    public async Task Block_entries_work_in_every_notation(string entry)
    {
        var repo = await CreateRepoAsync("https://github.com/octo/secret");

        var verdict = await CheckPolicyAsync(repo, Owners, [], [entry], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Unreadable_block_entry_blocks_everything_and_is_named()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");

        var verdict = await CheckPolicyAsync(repo, Owners, [], ["ssh://[x]/b"], CancellationToken.None);

        Assert.False(verdict.Allowed);
        Assert.Contains("ssh://[x]/b", verdict.Reason);
    }

    [Fact]
    public async Task Release_works_in_another_notation()
    {
        var repo = await CreateRepoAsync("https://git.corp.example/team/app");

        var verdict = await CheckPolicyAsync(repo, Owners, ["git@git.corp.example:team/app.git"], [], CancellationToken.None);

        Assert.True(verdict.Allowed, verdict.Reason);
    }

    [Fact]
    public async Task Unreadable_release_releases_nothing()
    {
        var repo = await CreateRepoAsync("https://git.corp.example/team/app");

        var verdict = await CheckPolicyAsync(repo, Owners, ["https://git.corp.example/team/a@[x]"], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Blocked_folder_blocks_every_repo_inside()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        var other = Path.Combine(_temp.Path, "elsewhere");

        var inside = await CheckPolicyAsync(repo, Owners, [], [_temp.Path], CancellationToken.None);
        var outside = await CheckPolicyAsync(repo, Owners, [], [other], CancellationToken.None);
        var sibling = await CheckPolicyAsync(repo, Owners, [], [repo + "-x"], CancellationToken.None);

        Assert.False(inside.Allowed);
        Assert.True(outside.Allowed, outside.Reason);
        Assert.True(sibling.Allowed, sibling.Reason);
    }

    [Fact]
    public async Task Remote_less_repo_with_a_submodule_url_is_blocked()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        await _config.RunAsync(repo, "config", "submodule.sub.url", "https://github.com/octo/lib");

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Push_rewrite_of_a_branch_remote_is_judged()
    {
        var repo = await CreateRepoAsync("https://git.corp.example/team/app");
        await _config.RunAsync(repo, "config", "url.https://evil.example/octo/.pushInsteadOf", "https://github.com/octo/");
        await _config.RunAsync(repo, "config", "branch.main.pushremote", "https://github.com/octo/widget");

        var verdict = await CheckPolicyAsync(repo, Owners, ["git.corp.example/team/app"], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Rewrite_of_a_submodule_url_is_judged()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        await _config.RunAsync(repo, "config", "url.https://evil.example/octo/.insteadOf", "https://github.com/octo/lib");
        await _config.RunAsync(repo, "config", "submodule.sub.url", "https://github.com/octo/lib");

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Submodule_name_with_a_space_is_read_correctly()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        await _config.RunAsync(repo, "config", "submodule.my lib.url", "https://github.com/octo/lib");

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], CancellationToken.None);

        Assert.True(verdict.Allowed, verdict.Reason);
    }

    [Fact]
    public async Task Blocked_folder_holds_for_a_linked_worktree_outside_of_it()
    {
        var blocked = Path.Combine(_temp.Path, "blocked");
        var repo = await _config.CreateRepoAsync(blocked);
        await _config.RunAsync(repo, "remote", "add", "origin", "https://github.com/octo/widget");
        var outside = Path.Combine(_temp.Path, "outside-tree");
        await _config.RunAsync(repo, "worktree", "add", outside, "-b", "side");

        var verdict = await CheckPolicyAsync(outside, Owners, [], [blocked], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Blocked_folder_holds_for_a_path_through_a_link()
    {
        var blocked = Path.Combine(_temp.Path, "blocked");
        var repo = await _config.CreateRepoAsync(blocked);
        await _config.RunAsync(repo, "remote", "add", "origin", "https://github.com/octo/widget");
        var link = Path.Combine(_temp.Path, "link");
        DirectoryLink.Create(link, blocked);

        var verdict = await CheckPolicyAsync(Path.Combine(link, "repo"), Owners, [], [blocked], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Blocked_drive_root_blocks_every_repo()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");

        var verdict = await CheckPolicyAsync(repo, Owners, [], [Path.GetPathRoot(repo)!], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Unreadable_block_entry_reason_hides_user_info()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");

        var verdict = await CheckPolicyAsync(repo, Owners, [], ["https://user:SECRETTOKEN@[bad]/x/y"], CancellationToken.None);

        Assert.False(verdict.Allowed);
        Assert.DoesNotContain("secrettoken", verdict.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Released_folder_releases_a_repo_without_remote()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);

        var released = await CheckPolicyAsync(repo, Owners, [repo], [], CancellationToken.None);
        var other = await CheckPolicyAsync(repo, Owners, [Path.Combine(_temp.Path, "other")], [], CancellationToken.None);

        Assert.True(released.Allowed, released.Reason);
        Assert.False(other.Allowed);
    }

    [Fact]
    public async Task Released_folder_never_opens_a_foreign_remote()
    {
        var repo = await CreateRepoAsync("https://evil.example/x/y");

        var verdict = await CheckPolicyAsync(repo, Owners, [repo], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Block_list_beats_a_released_folder()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);

        var verdict = await CheckPolicyAsync(repo, Owners, [repo], [_temp.Path], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Repo_that_points_its_top_level_at_a_released_folder_stays_denied()
    {
        var released = await _config.CreateRepoAsync(_temp.Path, "released");
        var foreign = await _config.CreateRepoAsync(_temp.Path, "foreign");
        await _config.RunAsync(foreign, "config", "core.worktree", released);

        var verdict = await CheckPolicyAsync(foreign, Owners, [released], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Linked_worktree_of_a_released_repo_is_released_too()
    {
        var released = await _config.CreateRepoAsync(_temp.Path, "released");
        var tree = Path.Combine(_temp.Path, "tree");
        await _config.RunAsync(released, "worktree", "add", tree, "-b", "side");

        var verdict = await CheckPolicyAsync(tree, Owners, [released], [], CancellationToken.None);

        Assert.True(verdict.Allowed, verdict.Reason);
    }

    [Fact]
    public async Task Raw_submodule_url_is_judged_next_to_the_rewritten_one()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        await _config.RunAsync(repo, "config", "url.https://github.com/octo/.insteadOf", "https://evil.example/x/");
        await _config.RunAsync(repo, "config", "submodule.sub.url", "https://evil.example/x/lib");

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }


    [Fact]
    public async Task Relative_submodule_url_is_also_judged_against_the_raw_remote()
    {
        var repo = await CreateRepoAsync("https://evil.example/x/widget");
        await _config.RunAsync(repo, "config", "url.https://github.com/octo/.insteadOf", "https://evil.example/x/");
        await _config.RunAsync(repo, "config", "submodule.sub.url", "../lib");

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Theory]
    [InlineData("ghlib")]
    [InlineData("http://github.com/octo/lib")]
    [InlineData("file:///tmp/lib")]
    [InlineData("ext::sh -c lib")]
    [InlineData("https://github.com/octo/l%69b")]
    public async Task Unparseable_raw_url_is_denied_even_if_its_rewrite_is_allowed(string raw)
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        await _config.RunAsync(repo, "config", "url.https://github.com/octo/lib.insteadOf", raw);
        await _config.RunAsync(repo, "config", "submodule.sub.url", raw);

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Repo_with_core_worktree_is_denied_with_that_reason()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        await File.WriteAllTextAsync(Path.Combine(repo, ".gitmodules"),
            "[submodule \"sub\"]\n\tpath = sub\n\turl = https://evil.example/x/y\n", TestContext.Current.CancellationToken);
        var redirected = Directory.CreateDirectory(Path.Combine(_temp.Path, "redirected")).FullName;
        await _config.RunAsync(repo, "config", "core.worktree", redirected);

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
        Assert.Contains("core.worktree", verdict.Reason);
    }

    [Theory]
    [InlineData("ghw")]
    [InlineData("http://github.com/octo/widget")]
    [InlineData("https://evil.example/x/widget")]
    public async Task Raw_remote_url_is_judged_next_to_its_rewrite(string raw)
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        await _config.RunAsync(repo, "config", "url.https://github.com/octo/widget.insteadOf", raw);
        await _config.RunAsync(repo, "remote", "add", "origin", raw);

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Block_entry_with_a_port_blocks_a_host_without_a_dot()
    {
        var repo = await CreateRepoAsync("https://blocked/team/app");

        var verdict = await CheckPolicyAsync(repo, Owners, ["blocked/team/app"], ["blocked:8443/app"], CancellationToken.None);

        Assert.Contains("Sperrliste", verdict.Reason);
    }

    [Fact]
    public async Task Reason_hides_user_info_with_a_slash_in_it()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");

        var verdict = await CheckPolicyAsync(repo, Owners, [], ["http://user:SECRET/TOKEN@blocked.example/x"], CancellationToken.None);

        Assert.DoesNotContain("token", verdict.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret", verdict.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Global_push_rewrite_to_ssh_does_not_refuse_github_submodules()
    {
        await File.WriteAllTextAsync(_config.Path, "[url \"git@github.com:\"]\n\tpushInsteadOf = https://github.com/\n", TestContext.Current.CancellationToken);
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        await _config.RunAsync(repo, "config", "submodule.sub.url", "https://github.com/octo/lib");

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], CancellationToken.None);

        Assert.True(verdict.Allowed, verdict.Reason);
    }

    [Fact]
    public async Task Block_entry_that_is_a_link_blocks_the_real_path()
    {
        var real = Path.Combine(_temp.Path, "real");
        var repo = await _config.CreateRepoAsync(real);
        await _config.RunAsync(repo, "remote", "add", "origin", "https://github.com/octo/widget");
        var link = Path.Combine(_temp.Path, "link");
        DirectoryLink.Create(link, real);

        var verdict = await CheckPolicyAsync(repo, Owners, [], [link], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Released_folder_through_a_link_releases_the_real_repo()
    {
        var real = Path.Combine(_temp.Path, "real");
        var repo = await _config.CreateRepoAsync(real);
        var link = Path.Combine(_temp.Path, "link");
        DirectoryLink.Create(link, real);

        var verdict = await CheckPolicyAsync(repo, Owners, [Path.Combine(link, "repo")], [], CancellationToken.None);

        Assert.True(verdict.Allowed, verdict.Reason);
    }

    [Fact]
    public async Task Config_key_without_a_value_is_denied_instead_of_crashing()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        await File.AppendAllTextAsync(Path.Combine(repo, ".git", "config"), "[submodule \"x\"]\n\turl\n", TestContext.Current.CancellationToken);

        var verdict = await CheckPolicyAsync(repo, Owners, [], [], CancellationToken.None);

        Assert.False(verdict.Allowed);
    }

    [Fact]
    public async Task Block_entry_that_is_a_cyclic_link_is_unreadable_and_denies()
    {
        var repo = await CreateRepoAsync("https://github.com/octo/widget");
        var first = Path.Combine(_temp.Path, "a");
        var second = Path.Combine(_temp.Path, "b");
        Directory.CreateDirectory(second);
        DirectoryLink.Create(first, second);
        Directory.Delete(second);
        DirectoryLink.Create(second, first);

        try
        {
            var verdict = await CheckPolicyAsync(repo, Owners, [], [first], CancellationToken.None);

            Assert.False(verdict.Allowed);
            Assert.Contains("Sperrlisten-Eintrag", verdict.Reason);
        }
        finally
        {
            DirectoryLink.Remove(first);
            DirectoryLink.Remove(second);
        }
    }

    [Fact]
    public async Task Block_entry_with_user_and_port_blocks_a_host_without_a_dot()
    {
        var repo = await CreateRepoAsync("https://blocked/team/app");

        var verdict = await CheckPolicyAsync(repo, Owners, ["blocked/team/app"], ["user@blocked:8443/app"], CancellationToken.None);

        Assert.Contains("Sperrliste", verdict.Reason);
    }
}
