using FloorZero.Engine;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class WorktreeManagerTests : IDisposable
{
    private static readonly GitIdentity Agent = new("Floor Zero Agent", "agent@floorzero.test");

    private readonly TempFolder _temp = new();
    private readonly OwnGitConfig _config = new();

    public void Dispose()
    {
        _config.Dispose();
        _temp.Dispose();
    }

    private string Root => Path.Combine(_temp.Path, "trees");

    private WorktreeManager Manager => NewManager(Root, Agent);

    private WorktreeManager NewManager(string root, GitIdentity? identity, TimeSpan? branchLimit = null) =>
        new(root, identity, branchLimit, _config.Variables);

    [Fact]
    public async Task Creates_tree_on_new_branch_from_base()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        await _config.RunAsync(repo, "branch", "base-line");
        await _config.CommitFileAsync(repo, "later.txt", "later", "add later file");

        var tree = await Manager.CreateAsync(repo, "feature/login", "base-line", TestContext.Current.CancellationToken);

        Assert.Equal("feature/login", tree.Branch);
        Assert.Equal(repo, tree.Repo);
        Assert.StartsWith(Root, tree.Path);
        Assert.Equal("feature/login", await _config.RunAsync(tree.Path, "branch", "--show-current"));
        Assert.True(File.Exists(Path.Combine(tree.Path, "README.md")));
        Assert.False(File.Exists(Path.Combine(tree.Path, "later.txt")));
    }

    [Fact]
    public async Task Existing_branch_gets_numbered_name()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);

        var first = await Manager.CreateAsync(repo, "feature/login", "main", TestContext.Current.CancellationToken);
        var second = await Manager.CreateAsync(repo, "feature/login", "main", TestContext.Current.CancellationToken);

        Assert.Equal("feature/login-2", second.Branch);
        Assert.NotEqual(first.Path, second.Path);
        Assert.True(Directory.Exists(second.Path));
        Assert.Equal("feature/login-2", await _config.RunAsync(second.Path, "branch", "--show-current"));
    }

    [Fact]
    public async Task Two_trees_of_one_repo_do_not_share_files()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        var first = await Manager.CreateAsync(repo, "feature/a", "main", TestContext.Current.CancellationToken);
        var second = await Manager.CreateAsync(repo, "feature/b", "main", TestContext.Current.CancellationToken);

        await File.WriteAllTextAsync(Path.Combine(first.Path, "only-in-a.txt"), "a", TestContext.Current.CancellationToken);

        Assert.False(File.Exists(Path.Combine(second.Path, "only-in-a.txt")));
        Assert.False(File.Exists(Path.Combine(repo, "only-in-a.txt")));
    }

    [Fact]
    public async Task Commit_uses_given_identity_not_global()
    {
        await File.WriteAllTextAsync(_config.Path, "[user]\n\tname = Global Person\n\temail = global@person.test\n", TestContext.Current.CancellationToken);
        var repo = await _config.CreateRepoAsync(_temp.Path);
        var tree = await Manager.CreateAsync(repo, "feature/who", "main", TestContext.Current.CancellationToken);

        await _config.CommitFileAsync(tree.Path, "agent.txt", "agent", "commit by agent");

        Assert.Equal("Floor Zero Agent <agent@floorzero.test>", await _config.RunAsync(tree.Path, "log", "-1", "--format=%an <%ae>"));
        Assert.Equal("Repo Owner", await _config.RunAsync(repo, "config", "user.name"));
    }

    [Fact]
    public async Task Missing_identity_throws()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => NewManager(Root, null).CreateAsync(repo, "feature/x", "main", TestContext.Current.CancellationToken));

        Assert.False(Directory.Exists(Root));
    }

    [Fact]
    public async Task Save_all_includes_new_files_and_respects_gitignore()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        await _config.CommitFileAsync(repo, ".gitignore", "*.log\n", "ignore logs");
        var tree = await Manager.CreateAsync(repo, "feature/save", "main", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(tree.Path, "new.txt"), "new", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(tree.Path, "noise.log"), "noise", TestContext.Current.CancellationToken);

        var saved = await Manager.SaveAllAsync(tree, "save work", TestContext.Current.CancellationToken);

        Assert.True(saved);
        var files = (await _config.RunAsync(tree.Path, "ls-files")).Split('\n', StringSplitOptions.TrimEntries);
        Assert.Contains("new.txt", files);
        Assert.DoesNotContain("noise.log", files);
        Assert.Equal("save work", await _config.RunAsync(tree.Path, "log", "-1", "--format=%s"));
        Assert.Equal("Floor Zero Agent", await _config.RunAsync(tree.Path, "log", "-1", "--format=%an"));
    }

    [Fact]
    public async Task Save_all_without_changes_returns_false()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        var tree = await Manager.CreateAsync(repo, "feature/idle", "main", TestContext.Current.CancellationToken);
        var before = await _config.RunAsync(tree.Path, "rev-parse", "HEAD");

        var saved = await Manager.SaveAllAsync(tree, "nothing", TestContext.Current.CancellationToken);

        Assert.False(saved);
        Assert.Equal(before, await _config.RunAsync(tree.Path, "rev-parse", "HEAD"));
    }

    [Theory]
    [InlineData("index.lock")]
    [InlineData("HEAD.lock")]
    public async Task Lock_that_a_killed_git_left_does_not_block_the_save(string file)
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        var tree = await Manager.CreateAsync(repo, "feature/locked", "main", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(tree.Path, "new.txt"), "new", TestContext.Current.CancellationToken);
        var left = await GitPathAsync(tree.Path, file);
        await File.WriteAllTextAsync(left, "", TestContext.Current.CancellationToken);

        Assert.True(await Manager.SaveAllAsync(tree, "save work", TestContext.Current.CancellationToken));

        Assert.False(File.Exists(left));
    }

    [Fact]
    public async Task Lock_that_is_freed_a_moment_later_does_not_fail_the_save()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        var tree = await Manager.CreateAsync(repo, "feature/held", "main", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(tree.Path, "new.txt"), "new", TestContext.Current.CancellationToken);
        var held = new FileStream(await GitPathAsync(tree.Path, "index.lock"), FileMode.CreateNew, FileAccess.Write, FileShare.None);

        var saving = Manager.SaveAllAsync(tree, "save work", TestContext.Current.CancellationToken);
        await Task.Delay(700, TestContext.Current.CancellationToken);
        await held.DisposeAsync();

        Assert.True(await saving);
    }

    [Fact]
    public async Task Save_leaves_the_locks_of_other_worktrees_alone()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        var tree = await Manager.CreateAsync(repo, "feature/own", "main", TestContext.Current.CancellationToken);
        var other = await Manager.CreateAsync(repo, "feature/other", "main", TestContext.Current.CancellationToken);
        string[] foreign = [await GitPathAsync(other.Path, "index.lock"), await GitPathAsync(other.Path, "HEAD.lock"), await GitPathAsync(repo, "index.lock")];
        foreach (var file in foreign)
        {
            await File.WriteAllTextAsync(file, "", TestContext.Current.CancellationToken);
        }

        await File.WriteAllTextAsync(Path.Combine(tree.Path, "new.txt"), "new", TestContext.Current.CancellationToken);
        await Manager.SaveAllAsync(tree, "save work", TestContext.Current.CancellationToken);

        Assert.All(foreign, file => Assert.True(File.Exists(file), file));
    }

    private async Task<string> GitPathAsync(string folder, string file) =>
        Path.GetFullPath(await _config.RunAsync(folder, "rev-parse", "--git-path", file), folder);

    [Fact]
    public async Task Remove_refuses_unsaved_changes()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        var tree = await Manager.CreateAsync(repo, "feature/dirty", "main", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(tree.Path, "unsaved.txt"), "unsaved", TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Manager.RemoveAsync(tree, TestContext.Current.CancellationToken));

        Assert.True(File.Exists(Path.Combine(tree.Path, "unsaved.txt")));
    }

    [Fact]
    public async Task Remove_deletes_saved_tree_but_keeps_branch()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        var tree = await Manager.CreateAsync(repo, "feature/done", "main", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(tree.Path, "work.txt"), "work", TestContext.Current.CancellationToken);
        await Manager.SaveAllAsync(tree, "save work", TestContext.Current.CancellationToken);

        await Manager.RemoveAsync(tree, TestContext.Current.CancellationToken);

        Assert.False(Directory.Exists(tree.Path));
        Assert.Equal("feature/done", await _config.RunAsync(repo, "branch", "--list", "feature/done", "--format=%(refname:short)"));
    }

    [Fact]
    public async Task Path_with_spaces_and_umlauts_works()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path, "mein Büro repo");
        var manager = NewManager(Path.Combine(_temp.Path, "Wörk trees"), Agent);

        var tree = await manager.CreateAsync(repo, "feature/übung", "main", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(tree.Path, "grüße.txt"), "hallo", TestContext.Current.CancellationToken);
        var saved = await manager.SaveAllAsync(tree, "save grüße", TestContext.Current.CancellationToken);
        await manager.RemoveAsync(tree, TestContext.Current.CancellationToken);

        Assert.True(saved);
        Assert.False(Directory.Exists(tree.Path));
        Assert.Equal("save grüße", await _config.RunAsync(repo, "log", "-1", "--format=%s", "feature/übung"));
    }

    [Fact]
    public async Task User_checkout_stays_untouched()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        var head = await _config.RunAsync(repo, "rev-parse", "HEAD");

        var tree = await Manager.CreateAsync(repo, "feature/other", "main", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(tree.Path, "agent.txt"), "agent", TestContext.Current.CancellationToken);
        await Manager.SaveAllAsync(tree, "save work", TestContext.Current.CancellationToken);
        await Manager.RemoveAsync(tree, TestContext.Current.CancellationToken);

        Assert.Equal("", await _config.RunAsync(repo, "status", "--porcelain"));
        Assert.Equal("main", await _config.RunAsync(repo, "branch", "--show-current"));
        Assert.Equal(head, await _config.RunAsync(repo, "rev-parse", "main"));
        Assert.Equal("hello\n", await File.ReadAllTextAsync(Path.Combine(repo, "README.md"), TestContext.Current.CancellationToken));
        Assert.Equal("Repo Owner", await _config.RunAsync(repo, "config", "--local", "user.name"));
    }

    [Theory]
    [InlineData("core.bare", "true")]
    [InlineData("core.worktree", "<repo>")]
    public async Task Repo_with_shared_bare_or_worktree_setting_is_refused_untouched(string key, string value)
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        await _config.RunAsync(repo, "config", key, value.Replace("<repo>", repo));
        var configFile = Path.Combine(repo, ".git", "config");
        var before = await File.ReadAllTextAsync(configFile, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Manager.CreateAsync(repo, "feature/x", "main", CancellationToken.None));

        Assert.Equal(before, await File.ReadAllTextAsync(configFile, TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(Root));
    }

    [Fact]
    public async Task Global_author_committer_signing_and_environment_do_not_win()
    {
        await File.WriteAllTextAsync(_config.Path,
            "[author]\n\tname = Global Author\n\temail = author@global.test\n[committer]\n\tname = Global Committer\n\temail = committer@global.test\n[commit]\n\tgpgsign = true\n[gpg]\n\tprogram = false\n",
            TestContext.Current.CancellationToken);
        var repo = await _config.CreateRepoAsync(_temp.Path);
        var tree = await Manager.CreateAsync(repo, "feature/who", "main", CancellationToken.None);
        await File.WriteAllTextAsync(Path.Combine(tree.Path, "a.txt"), "a", TestContext.Current.CancellationToken);
        var inherited = new Dictionary<string, string>(_config.Variables) { ["GIT_COMMITTER_NAME"] = "Env Committer" };

        await new WorktreeManager(Root, Agent, gitVariables: inherited).SaveAllAsync(tree, "save", CancellationToken.None);

        Assert.Equal("Floor Zero Agent <agent@floorzero.test>|Floor Zero Agent <agent@floorzero.test>",
            await _config.RunAsync(tree.Path, "log", "-1", "--format=%an <%ae>|%cn <%ce>"));
    }

    [Fact]
    public async Task Remove_refuses_untracked_files_even_if_status_hides_them()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        await _config.RunAsync(repo, "config", "status.showUntrackedFiles", "no");
        var tree = await Manager.CreateAsync(repo, "feature/hidden", "main", CancellationToken.None);
        await File.WriteAllTextAsync(Path.Combine(tree.Path, "new.txt"), "new", TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Manager.RemoveAsync(tree, CancellationToken.None));

        Assert.True(File.Exists(Path.Combine(tree.Path, "new.txt")));
    }

    [Fact]
    public async Task Failed_create_leaves_no_tree_and_no_branch()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        await _config.RunAsync(repo, "config", "filter.boom.smudge", "false");
        await _config.RunAsync(repo, "config", "filter.boom.required", "true");
        await File.WriteAllTextAsync(Path.Combine(repo, ".git", "info", "attributes"), "README.md filter=boom\n", TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Manager.CreateAsync(repo, "feature/fail", "main", CancellationToken.None));

        Assert.Equal("", await _config.RunAsync(repo, "branch", "--list", "feature/fail"));
        Assert.Single((await _config.RunAsync(repo, "worktree", "list")).Split('\n'));
        Assert.Empty(Directory.Exists(Root) ? Directory.EnumerateDirectories(Root, "feature-fail*", SearchOption.AllDirectories) : []);
    }

    [Fact]
    public async Task Hooks_of_the_user_do_not_block_create_or_save()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        foreach (var hook in new[] { "pre-commit", "post-checkout" })
        {
            var file = Path.Combine(repo, ".git", "hooks", hook);
            await File.WriteAllTextAsync(file, "#!/bin/sh\nexit 1\n", TestContext.Current.CancellationToken);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        var tree = await Manager.CreateAsync(repo, "feature/hooks", "main", CancellationToken.None);
        await File.WriteAllTextAsync(Path.Combine(tree.Path, "a.txt"), "a", TestContext.Current.CancellationToken);

        Assert.True(await Manager.SaveAllAsync(tree, "save", CancellationToken.None));
    }

    [Fact]
    public async Task Parallel_creates_with_one_branch_name_all_get_numbered_names()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);

        var trees = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => Manager.CreateAsync(repo, "feature/same", "main", CancellationToken.None)));

        Assert.Equal(6, trees.Select(tree => tree.Branch).Distinct().Count());
        Assert.All(trees, tree => Assert.True(Directory.Exists(tree.Path)));
    }

    [Fact]
    public async Task Same_named_repos_in_parallel_get_their_own_folders()
    {
        var repos = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(index => _config.CreateRepoAsync(Path.Combine(_temp.Path, $"p{index}"), "repo")));

        var trees = await Task.WhenAll(repos.Select(repo => Manager.CreateAsync(repo, "feature/same", "main", CancellationToken.None)));

        Assert.Equal(6, trees.Select(tree => tree.Path).Distinct().Count());
        Assert.All(trees, tree => Assert.True(File.Exists(Path.Combine(tree.Path, "README.md"))));
    }

    [Fact]
    public async Task Cancel_during_create_leaves_no_branch_and_no_worktree()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        await _config.RunAsync(repo, "config", "filter.slow.smudge", "sleep 30; cat");
        await _config.RunAsync(repo, "config", "filter.slow.required", "true");
        await File.WriteAllTextAsync(Path.Combine(repo, ".git", "info", "attributes"), "README.md filter=slow\n", TestContext.Current.CancellationToken);
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(3));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Manager.CreateAsync(repo, "feature/slow", "main", cancel.Token));

        Assert.Equal("", await _config.RunAsync(repo, "branch", "--list", "feature/slow"));
        Assert.Single((await _config.RunAsync(repo, "worktree", "list")).Split('\n'));
    }

    [Fact]
    public async Task Branch_from_a_remote_branch_does_not_track_it()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        await _config.RunAsync(repo, "remote", "add", "origin", "https://github.com/octo/widget");
        await _config.RunAsync(repo, "update-ref", "refs/remotes/origin/main", "HEAD");

        var tree = await Manager.CreateAsync(repo, "feature/free", "origin/main", CancellationToken.None);

        var upstream = await Git.RunAsync(tree.Path, ["config", "--get", "branch.feature/free.merge"], CancellationToken.None, variables: _config.Variables);
        Assert.Equal(1, upstream.ExitCode);
    }

    [Fact]
    public async Task Create_leaves_a_path_that_git_finds_occupied_alone_and_takes_the_next_one()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        var probe = await Manager.CreateAsync(repo, "feature/probe", "main", CancellationToken.None);
        var occupied = Path.Combine(Path.GetDirectoryName(probe.Path)!, "feature-keep");
        await File.WriteAllTextAsync(occupied, "not a folder", TestContext.Current.CancellationToken);

        var tree = await Manager.CreateAsync(repo, "feature/keep", "main", CancellationToken.None);

        Assert.Equal("feature/keep-2", tree.Branch);
        Assert.Equal("not a folder", await File.ReadAllTextAsync(occupied, TestContext.Current.CancellationToken));
        Assert.Equal("", await _config.RunAsync(repo, "branch", "--list", "feature/keep"));
    }

    [Theory]
    [InlineData("separator")]
    [InlineData("case")]
    [InlineData("link")]
    public async Task Failed_neighbour_in_another_spelling_never_deletes_a_live_tree(string spelling)
    {
        Assert.SkipUnless(spelling != "case" || OperatingSystem.IsWindows(), "Paths differ by case here.");
        var holder = Directory.CreateDirectory(Path.Combine(_temp.Path, "holder")).FullName;
        var repo = await _config.CreateRepoAsync(holder);
        var link = Path.Combine(_temp.Path, "link");
        DirectoryLink.Create(link, holder);
        var other = spelling switch { "separator" => repo + Path.DirectorySeparatorChar, "case" => repo.ToUpperInvariant(), _ => Path.Combine(link, "repo") };
        await InstallBranchHookAsync(repo, "prepared", "feature/a", "touch \"$(git rev-parse --git-common-dir)/reached\"; sleep 4");

        var slow = Manager.CreateAsync(other, "feature/a", "main", CancellationToken.None);
        while (!File.Exists(Path.Combine(repo, ".git", "reached")))
        {
            Assert.False(slow.IsCompleted);
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        var tree = await Manager.CreateAsync(repo, "feature-a", "main", CancellationToken.None);
        var work = Path.Combine(tree.Path, "work.txt");
        await File.WriteAllTextAsync(work, "unsaved", TestContext.Current.CancellationToken);
        var neighbour = await slow;

        Assert.NotEqual(tree.Path, neighbour.Path);
        Assert.True(File.Exists(work));
    }

    [Fact]
    public async Task Failing_checkout_that_prints_already_exists_fails_instead_of_looping()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        await _config.RunAsync(repo, "config", "filter.boom.smudge", "echo already exists >&2; false");
        await _config.RunAsync(repo, "config", "filter.boom.required", "true");
        await File.WriteAllTextAsync(Path.Combine(repo, ".git", "info", "attributes"), "README.md filter=boom\n", TestContext.Current.CancellationToken);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Manager.CreateAsync(repo, "feature/boom", "main", limit.Token));
    }

    private static async Task InstallBranchHookAsync(string repo, string phase, string branch, string action)
    {
        var hook = Path.Combine(repo, ".git", "hooks", "reference-transaction");
        await File.WriteAllTextAsync(hook,
            $"#!/bin/sh\n[ \"$1\" = {phase} ] && grep -q refs/heads/{branch}$ && {{ {action}; }}\nexit 0\n", TestContext.Current.CancellationToken);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(hook, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public async Task Failed_worktree_add_spares_a_folder_that_another_process_made()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        var probe = await Manager.CreateAsync(repo, "feature/probe", "main", CancellationToken.None);
        var foreign = Path.Combine(Path.GetDirectoryName(probe.Path)!, "feature-foreign");
        var unix = foreign.Replace('\\', '/');
        await InstallBranchHookAsync(repo, "committed", "feature/foreign",
            $"mkdir '{unix}'; echo foreign > '{unix}/work.txt'; rm \"$(git rev-parse --git-common-dir)/refs/heads/feature/foreign\"");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Manager.CreateAsync(repo, "feature/foreign", "main", CancellationToken.None));

        Assert.True(File.Exists(Path.Combine(foreign, "work.txt")));
    }

    [Fact]
    public async Task Cancel_spares_a_branch_that_another_process_made()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        await _config.RunAsync(repo, "checkout", "-q", "-b", "side");
        await _config.CommitFileAsync(repo, "own.txt", "own", "own work");
        var own = await _config.RunAsync(repo, "rev-parse", "HEAD");
        await _config.RunAsync(repo, "checkout", "-q", "main");
        await InstallBranchHookAsync(repo, "prepared", "feature/other",
            $"d=\"$(git rev-parse --git-common-dir)\"; [ -f \"$d/reached\" ] && exit 0; echo {own} > \"$d/refs/heads/feature/other\"; rm \"$d/refs/heads/feature/other.lock\"; touch \"$d/reached\"; sleep 3; exit 1");
        using var cancel = new CancellationTokenSource();

        var create = Manager.CreateAsync(repo, "feature/other", "main", cancel.Token);
        while (!File.Exists(Path.Combine(repo, ".git", "reached")))
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        await cancel.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => create);

        Assert.Equal(own, await _config.RunAsync(repo, "rev-parse", "refs/heads/feature/other"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(80)]
    [InlineData(200)]
    [InlineData(400)]
    public async Task Cancel_at_any_moment_keeps_an_older_branch_of_the_same_name(int delayMs)
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        await _config.RunAsync(repo, "checkout", "-q", "-b", "feature/old");
        await _config.CommitFileAsync(repo, "old.txt", "old", "finished work");
        var old = await _config.RunAsync(repo, "rev-parse", "HEAD");
        await _config.RunAsync(repo, "checkout", "-q", "main");
        using var cancel = new CancellationTokenSource(delayMs);

        try
        {
            await Manager.CreateAsync(repo, "feature/old", "main", cancel.Token);
        }
        catch (OperationCanceledException)
        {
        }

        Assert.Equal(old, await _config.RunAsync(repo, "rev-parse", "refs/heads/feature/old"));
    }

    [Theory]
    [InlineData("-D", "main")]
    [InlineData("-f", "main")]
    [InlineData("--force", "main")]
    [InlineData("", "main")]
    [InlineData("a..b", "main")]
    [InlineData("a b", "main")]
    [InlineData("refs/heads/-x", "main")]
    [InlineData("feature/ok", "-D")]
    [InlineData("feature/ok", "--all")]
    [InlineData("feature/ok", "")]
    public async Task Unsafe_branch_or_base_values_are_refused_before_git_changes_anything(string branch, string baseRef)
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        var before = await _config.RunAsync(repo, "for-each-ref");

        var exception = await Assert.ThrowsAnyAsync<ArgumentException>(
            () => Manager.CreateAsync(repo, branch, baseRef, CancellationToken.None));

        Assert.Contains(baseRef == "main" ? branch : baseRef, exception.Message);
        Assert.Equal(before, await _config.RunAsync(repo, "for-each-ref"));
        Assert.False(Directory.Exists(Root));
    }

    [Fact]
    public async Task Branch_limit_names_the_lock_frees_the_repo_and_deletes_nothing()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        await InstallBranchHookAsync(repo, "committed", "feature/hang",
            "d=\"$(git rev-parse --git-common-dir)\"; [ -f \"$d/hung\" ] || { touch \"$d/hung\"; sleep 30; }");
        var limited = NewManager(Root, Agent, TimeSpan.FromSeconds(3));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => limited.CreateAsync(repo, "feature/hang", "main", CancellationToken.None));
        var next = await Manager.CreateAsync(repo, "feature/next", "main", CancellationToken.None);

        Assert.Contains("refs/heads/feature/hang.lock", exception.Message);
        Assert.Equal("feature/hang", (await _config.RunAsync(repo, "branch", "--list", "feature/hang")).TrimStart('*', ' '));
        Assert.True(Directory.Exists(next.Path));
    }

    [Fact]
    public async Task Branch_with_a_nul_character_is_refused_and_creates_nothing()
    {
        var repo = await _config.CreateRepoAsync(_temp.Path);
        await _config.RunAsync(repo, "branch", "side");
        var before = await _config.RunAsync(repo, "for-each-ref");

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => Manager.CreateAsync(repo, "a\0b", "side", CancellationToken.None));

        Assert.Equal(before, await _config.RunAsync(repo, "for-each-ref"));
        Assert.False(Directory.Exists(Root));
    }

    [Fact]
    public async Task Folder_without_a_repo_gets_the_unreadable_repo_message()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_temp.Path, "plain")).FullName;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Manager.CreateAsync(folder, "feature/x", "main", CancellationToken.None));

        Assert.Contains("not a readable git repo", exception.Message);
    }
}
