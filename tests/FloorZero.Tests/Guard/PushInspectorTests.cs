using System.Text;
using System.Text.Json;
using FloorZero.Core.Guarding;
using FloorZero.Engine;
using FloorZero.Host.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Guard;

public sealed class PushInspectorTests : IAsyncLifetime
{
    private const string Push = "git push origin main";

    private readonly TempFolder _folder = new();
    private readonly string _secret = TestSecret.GitHubToken();
    private string _repo = string.Empty;

    public async ValueTask InitializeAsync()
    {
        _repo = await TestRepo.CreateAsync(_folder.Path);
        await TestRemote.AddAsync(_repo, _folder.Path);
    }

    public ValueTask DisposeAsync()
    {
        _folder.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Push_with_token_in_new_commit_is_denied_without_showing_it()
    {
        await CommitAsync("config.txt", $"first\nkey {_secret}\n");
        var commit = await TestRepo.RunAsync(_repo, "rev-parse", "HEAD");

        var decision = await InspectAsync(Push);

        AssertSecret(decision, commit[..10], "config.txt", "Zeile 2");
    }

    [Fact]
    public async Task Secret_removed_in_later_commit_is_still_denied()
    {
        await CommitAsync("config.txt", _secret);
        await CommitAsync("config.txt", "clean\n");

        AssertSecret(await InspectAsync(Push), "config.txt");
    }

    [Fact]
    public async Task Clean_push_passes()
    {
        await CommitAsync("config.txt", "clean\n");

        Assert.Null(await InspectAsync(Push));
    }

    [Fact]
    public async Task Push_of_new_branch_without_upstream_is_inspected()
    {
        await TestRepo.RunAsync(_repo, "switch", "-c", "feature/new");
        await CommitAsync("config.txt", _secret);

        AssertSecret(await InspectAsync("git push -u origin feature/new"), "config.txt");
    }

    [Fact]
    public async Task Pushed_history_is_not_read_again()
    {
        await CommitAsync("config.txt", _secret);
        await TestRepo.RunAsync(_repo, "push", "origin", "main");
        await CommitAsync("other.txt", "clean\n");

        Assert.Null(await InspectAsync(Push));
    }

    [Fact]
    public async Task Secret_in_file_marked_binary_is_found()
    {
        await CommitAsync(".gitattributes", "*.dat binary\n");
        await CommitAsync("data.dat", $"\0\u0001{_secret}\0");

        AssertSecret(await InspectAsync(Push), "data.dat");
    }

    [Fact]
    public async Task Secret_in_utf16_file_is_found()
    {
        await File.WriteAllTextAsync(Path.Combine(_repo, "wide.txt"), _secret, Encoding.Unicode, TestContext.Current.CancellationToken);
        await TestRepo.RunAsync(_repo, "add", "wide.txt");
        await TestRepo.RunAsync(_repo, "commit", "-m", "add wide file");

        AssertSecret(await InspectAsync(Push), "wide.txt");
    }

    [Fact]
    public async Task Secret_in_merge_commit_is_found()
    {
        await TestRepo.RunAsync(_repo, "switch", "-c", "side");
        await CommitAsync("side.txt", "side\n");
        await TestRepo.RunAsync(_repo, "switch", "main");
        await CommitAsync("main.txt", "main\n");
        await TestRepo.RunAsync(_repo, "merge", "--no-commit", "--no-ff", "side");
        await CommitAsync("merged.txt", _secret);

        AssertSecret(await InspectAsync(Push), "merged.txt");
    }

    [Fact]
    public async Task Secret_in_commit_message_is_found()
    {
        await TestRepo.CommitFileAsync(_repo, "a.txt", "a\n", $"add file\n\nkey {_secret}");

        AssertSecret(await InspectAsync(Push), "Commit-Nachricht", "Zeile 3");
    }

    [Theory]
    [InlineData("key {secret}")]
    [InlineData("add file\n\nkey {secret}")]
    public async Task Secret_in_message_without_line_break_is_found(string message)
    {
        var file = Path.Combine(_folder.Path, "message.txt");
        await File.WriteAllTextAsync(file, message.Replace("{secret}", _secret), TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(_repo, "a.txt"), "a\n", TestContext.Current.CancellationToken);
        await TestRepo.RunAsync(_repo, "add", "a.txt");
        await TestRepo.RunAsync(_repo, "commit", "--cleanup=verbatim", "-F", file);

        AssertSecret(await InspectAsync(Push), "Commit-Nachricht");
    }

    [Theory]
    [InlineData("color.ui", "always")]
    [InlineData("i18n.logOutputEncoding", "UTF-16")]
    [InlineData("log.showRoot", "false")]
    [InlineData("log.diffMerges", "off")]
    [InlineData("diff.relative", "true")]
    [InlineData("diff.noprefix", "true")]
    public async Task Repo_setting_does_not_hide_a_secret(string key, string value)
    {
        await TestRepo.RunAsync(_repo, "config", key, value);
        Directory.CreateDirectory(Path.Combine(_repo, "sub"));
        await TestRepo.RunAsync(_repo, "switch", "--orphan", "fresh");
        await CommitAsync("config.txt", _secret);

        AssertSecret(await InspectAsync("cd sub && git push origin fresh"), "config.txt");
    }

    [Fact]
    public async Task Textconv_of_the_repo_does_not_hide_a_secret()
    {
        await CommitAsync(".gitattributes", "*.txt diff=blank\n");
        await TestRepo.RunAsync(_repo, "config", "diff.blank.textconv", "true");
        await CommitAsync("config.txt", _secret);

        AssertSecret(await InspectAsync(Push), "config.txt");
    }

    [Fact]
    public async Task Replaced_commit_does_not_hide_a_secret()
    {
        await CommitAsync("config.txt", _secret);
        var dirty = await TestRepo.RunAsync(_repo, "rev-parse", "HEAD");
        await TestRepo.RunAsync(_repo, "switch", "-c", "clean", "HEAD~1");
        await CommitAsync("config.txt", "clean\n");
        var clean = await TestRepo.RunAsync(_repo, "rev-parse", "HEAD");
        await TestRepo.RunAsync(_repo, "switch", "main");
        await TestRepo.RunAsync(_repo, "replace", dirty, clean);

        AssertSecret(await InspectAsync(Push), "config.txt");
    }

    [Fact]
    public async Task Commit_known_on_another_remote_is_still_read()
    {
        await CommitAsync("config.txt", _secret);
        await TestRemote.AddAsync(_repo, _folder.Path, "second");

        AssertSecret(await InspectAsync(Push), "config.txt");
    }

    [Fact]
    public async Task Unreadable_history_is_denied()
    {
        await CommitAsync("config.txt", "clean\n");
        var blob = await TestRepo.RunAsync(_repo, "rev-parse", "HEAD:config.txt");
        var file = Path.Combine(_repo, ".git", "objects", blob[..2], blob[2..]);
        File.SetAttributes(file, FileAttributes.Normal);
        File.Delete(file);

        Assert.Equal("push", (await InspectAsync(Push))?.Rule);
    }

    [Fact]
    public async Task Branch_is_read_when_the_name_means_something_else_too()
    {
        await TestRepo.RunAsync(_repo, "switch", "-c", "stash");
        await CommitAsync("config.txt", _secret);
        await TestRepo.RunAsync(_repo, "switch", "main");
        await File.WriteAllTextAsync(Path.Combine(_repo, "README.md"), "changed\n", TestContext.Current.CancellationToken);
        await TestRepo.RunAsync(_repo, "stash", "push");

        AssertSecret(await InspectAsync("git push origin stash"), "config.txt");
    }

    [Theory]
    [InlineData("https://example.org/acme/app.git", "git@example.org:acme/app.git", true)]
    [InlineData("https://example.org/acme/app", "ssh://git@example.org/acme/app.git", true)]
    [InlineData("https://example.org/acme/app.git", "https://example.org/acme/other.git", false)]
    [InlineData("../origin.git", "../other.git", false)]
    public async Task Push_address_must_name_the_same_repo(string fetch, string push, bool same)
    {
        await TestRepo.RunAsync(_repo, "remote", "set-url", "origin", fetch);
        await TestRepo.RunAsync(_repo, "remote", "set-url", "--push", "origin", push);
        await CommitAsync("config.txt", "clean\n");

        var decision = await InspectAsync(Push);

        Assert.Equal(same ? null : "push", decision?.Rule);
    }

    [Fact]
    public async Task Second_push_address_is_denied()
    {
        await TestRepo.RunAsync(_repo, "remote", "set-url", "--add", "origin", "https://example.org/acme/copy.git");

        Assert.Equal("push", (await InspectAsync(Push))?.Rule);
    }

    [Theory]
    [InlineData("git push origin main 2>&1 | tail -5")]
    [InlineData("git push origin main | cat")]
    [InlineData("git push origin main && echo done")]
    [InlineData("git push origin main || true")]
    [InlineData("git push origin main; echo \"exit $?\"")]
    [InlineData("git push origin main && git log --oneline | head -3")]
    [InlineData("git push origin main 2>&1 | grep -v remote | wc -l")]
    [InlineData("echo x && git push origin main")]
    [InlineData("printf done && git push origin main")]
    [InlineData("sleep 1 && git push origin main")]
    [InlineData("set -e && git push origin main")]
    [InlineData("set -euo pipefail; git push origin main | tail -5")]
    public async Task Reading_the_output_of_a_push_is_allowed(string command)
    {
        await CommitAsync("config.txt", "clean\n");

        Assert.Null(await InspectAsync(command));
    }

    [Fact]
    public async Task Lfs_pointer_is_denied()
    {
        await CommitAsync("big.bin", "version https://git-lfs.github.com/spec/v1\noid sha256:00\nsize 1\n");

        var decision = await InspectAsync(Push);

        Assert.Equal("push", decision?.Rule);
        Assert.Contains("LFS", decision!.Reason);
    }

    [Fact]
    public async Task Too_long_line_is_denied_with_its_own_reason()
    {
        await CommitAsync("min.js", new string('x', 2_000_001));

        var decision = await InspectAsync(Push);

        Assert.Equal("push", decision?.Rule);
        Assert.Contains("Zeile zu lang", decision!.Reason);
    }

    [Theory]
    [InlineData("git -C \"{repo}\" push origin main")]
    [InlineData("cd \"{repo}\" && git push origin main")]
    [InlineData("git push origin +main:other")]
    [InlineData("git push origin side main")]
    [InlineData("git status && git log --oneline -3 2>&1 && git push origin main > /dev/null")]
    public async Task Every_form_of_push_is_inspected(string command)
    {
        await TestRepo.RunAsync(_repo, "branch", "side");
        await CommitAsync("config.txt", _secret);

        AssertSecret(await InspectAsync(command.Replace("{repo}", _repo.Replace('\\', '/'))), "config.txt");
    }

    [Theory]
    [InlineData("git add . && git commit -m x && git push origin main")]
    [InlineData("git push origin main; git commit --amend --no-edit")]
    [InlineData("git fetch origin && git push origin main")]
    [InlineData("git push origin main && tee x")]
    [InlineData("git push origin main | tail -5 > x")]
    [InlineData("git log -1 --output=x && git push origin main")]
    [InlineData("git status > x && git push origin main")]
    [InlineData("git status $(git commit -m x) && git push origin main")]
    [InlineData("ssh build@example.org git push origin main")]
    public async Task Commit_and_push_in_one_call_is_denied(string command)
    {
        var decision = await InspectAsync(command);

        Assert.Equal((Verdict.Deny, "push"), (decision?.Verdict, decision?.Rule));
        Assert.Contains("eigenen Aufruf", decision!.Reason);
    }

    [Theory]
    [InlineData("git push upstream main")]
    [InlineData("git push https://example.org/acme.git main")]
    [InlineData("git push origin nothing")]
    [InlineData("git push --follow-tags origin main")]
    [InlineData("git push --repo=origin origin main")]
    [InlineData("git --git-dir=.git push origin main")]
    [InlineData("git -C missing push origin main")]
    public async Task Unknown_range_is_denied(string command)
    {
        var decision = await InspectAsync(command);

        Assert.Equal((Verdict.Deny, "push"), (decision?.Verdict, decision?.Rule));
    }

    [Theory]
    [InlineData("push.followTags", "true")]
    [InlineData("push.recurseSubmodules", "on-demand")]
    [InlineData("push.recurseSubmodules", "only")]
    public async Task Setting_that_sends_more_is_denied(string key, string value)
    {
        await TestRepo.RunAsync(_repo, "config", key, value);

        Assert.Equal("push", (await InspectAsync(Push))?.Rule);
    }

    [Theory]
    [InlineData("git push origin v1")]
    [InlineData("git push --tags origin")]
    public async Task Tag_with_message_is_denied(string command)
    {
        await TestRepo.RunAsync(_repo, "tag", "-a", "v1", "-m", "release");

        Assert.Equal("push", (await InspectAsync(command))?.Rule);
    }

    [Fact]
    public async Task Commit_of_a_plain_tag_is_inspected()
    {
        await TestRepo.RunAsync(_repo, "switch", "-c", "side");
        await CommitAsync("config.txt", _secret);
        await TestRepo.RunAsync(_repo, "tag", "v1");
        await TestRepo.RunAsync(_repo, "switch", "main");

        AssertSecret(await InspectAsync("git push origin --tags"), "config.txt");
    }

    [Theory]
    [InlineData("git push -n origin main")]
    [InlineData("git push origin --delete old")]
    [InlineData("git push origin :old")]
    public async Task Push_that_sends_nothing_passes(string command)
    {
        await CommitAsync("config.txt", _secret);

        Assert.Null(await InspectAsync(command));
    }

    [Fact]
    public async Task Too_much_added_text_is_denied()
    {
        var line = new string('x', 1023) + "\n";
        await CommitAsync("big.txt", string.Concat(Enumerable.Repeat(line, 51 * 1024)));

        var decision = await InspectAsync(Push);

        Assert.Equal("push", decision?.Rule);
        Assert.Contains("50 MB", decision!.Reason);
    }

    [Fact]
    public async Task Call_without_push_is_not_touched() =>
        Assert.Null(await PushInspector.InspectAsync(Request("git status && ls", Path.Combine(_folder.Path, "missing")), RepoChecks.Allow, TestContext.Current.CancellationToken));

    [Theory]
    [InlineData("git push origin main")]
    [InlineData("git push origin --delete feature/old")]
    public async Task Push_from_a_repo_that_is_not_released_is_denied(string command)
    {
        await CommitAsync("config.txt", "clean\n");

        var decision = await PushInspector.InspectAsync(Request(command, _repo),
            (_, _) => Task.FromResult(new RepoVerdict(false, "Die Gegenstelle ist nicht freigegeben.")), TestContext.Current.CancellationToken);

        Assert.Equal((Verdict.Deny, "push"), (decision?.Verdict, decision?.Rule));
        Assert.Contains("Die Gegenstelle ist nicht freigegeben.", decision!.Reason);
    }

    [Theory]
    [InlineData("git push origin main")]
    [InlineData("cd .. && git -C repo push origin main")]
    public async Task Repo_check_gets_the_folder_of_the_push(string command)
    {
        var asked = new List<string>();

        await PushInspector.InspectAsync(Request(command, _repo), (folder, ct) =>
        {
            asked.Add(Path.GetFullPath(folder));
            return RepoChecks.Allow(folder, ct);
        }, TestContext.Current.CancellationToken);

        Assert.Equal([_repo], asked);
    }

    [Fact]
    public async Task Remote_added_after_the_start_stops_the_push()
    {
        await TestRepo.RunAsync(_repo, "remote", "remove", "origin");
        await TestRepo.RunAsync(_repo, "remote", "add", "other", "https://git.example.org/someone/tool.git");
        await using var guard = new GuardFixture();
        await guard.StartAsync(folder: _repo, repoCheck: (folder, ct) => RepoPolicy.CheckAsync(folder, [], [_folder.Path], [], ct));

        var reply = await guard.BashAsync("git push other main:feature/x");

        Assert.Equal("deny", reply.Decision);
        Assert.Contains("git.example.org", reply.Reason);
    }

    [Fact]
    public async Task Allowed_push_with_a_secret_is_denied()
    {
        const string push = "git push origin feature/new";
        await using var guard = new GuardFixture();
        await guard.StartAsync(folder: _repo);
        await TestRepo.RunAsync(_repo, "switch", "-c", "feature/new");
        await CommitAsync("config.txt", _secret);

        var first = await guard.BeforeAsync(push);
        var second = await guard.BashAsync(push);

        Assert.Equal(("deny", "deny"), (first.Decision, second.Decision));
        Assert.Contains("Geheimnis", second.Reason);
    }

    [Fact]
    public async Task Approval_is_not_used_when_push_is_denied()
    {
        const string force = "git push --force origin main";
        await using var guard = new GuardFixture();
        await guard.StartAsync(folder: _repo);
        await guard.BashAsync(force);
        guard.Approvals.Grant();
        await CommitAsync("config.txt", _secret);

        var reply = await guard.BashAsync(force);

        Assert.Equal("deny", reply.Decision);
        Assert.DoesNotContain(_secret, reply.Body);
        Assert.Single(guard.Approvals.Asked);
    }

    private Task CommitAsync(string file, string content) => TestRepo.CommitFileAsync(_repo, file, content, "change file");

    private Task<GuardDecision?> InspectAsync(string command) =>
        PushInspector.InspectAsync(Request(command, _repo), RepoChecks.Allow, TestContext.Current.CancellationToken);

    private static ToolRequest Request(string command, string folder) =>
        new("s1", "Bash", JsonSerializer.SerializeToElement(new { command }), folder);

    private void AssertSecret(GuardDecision? decision, params string[] parts)
    {
        Assert.Equal((Verdict.Deny, "secret"), (decision?.Verdict, decision?.Rule));
        Assert.All(parts, part => Assert.Contains(part, decision!.Reason));
        Assert.DoesNotContain(_secret[..8], decision!.Reason);
    }
}
