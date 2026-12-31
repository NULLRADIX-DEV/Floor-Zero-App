using FloorZero.Engine;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

[Collection(typeof(EnvironmentCollection))]
public sealed class GitTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly IsolatedGitConfig _config = new();

    public void Dispose()
    {
        _config.Dispose();
        _temp.Dispose();
    }

    [Fact]
    public async Task Output_and_error_come_back_separately()
    {
        var repo = await TestRepo.CreateAsync(_temp.Path);

        var version = await Git.RunAsync(repo, ["--version"], TestContext.Current.CancellationToken);
        var failure = await Git.RunAsync(repo, ["rev-parse", "--verify", "no-such-ref"], TestContext.Current.CancellationToken);

        Assert.StartsWith("git version", version.Output);
        Assert.Equal("", version.Error);
        Assert.NotEqual(0, failure.ExitCode);
        Assert.NotEqual("", failure.Error);
    }

    [Fact]
    public async Task Arguments_are_not_interpreted_by_a_shell()
    {
        var repo = await TestRepo.CreateAsync(_temp.Path);
        const string message = "a && echo hacked; $(whoami) `id` \"quoted\"";

        await TestRepo.CommitFileAsync(repo, "a.txt", "a", message);

        Assert.Equal(message, await TestRepo.RunAsync(repo, "log", "-1", "--format=%s"));
    }

    [Fact]
    public async Task Variables_of_a_call_reach_git_and_leave_the_process_alone()
    {
        var repo = await TestRepo.CreateAsync(_temp.Path);
        using var own = new OwnGitConfig();
        await File.WriteAllTextAsync(own.Path, "[floorzero]\n\tmark = own\n", TestContext.Current.CancellationToken);

        Assert.Equal("own", await own.RunAsync(repo, "config", "--get", "floorzero.mark"));
        var without = await Git.RunAsync(repo, ["config", "--get", "floorzero.mark"], TestContext.Current.CancellationToken);
        Assert.Equal(1, without.ExitCode);
    }

    [Fact]
    public async Task Output_is_read_as_utf8()
    {
        var repo = await TestRepo.CreateAsync(_temp.Path);

        await TestRepo.CommitFileAsync(repo, "a.txt", "a", "Grüße aus Köln 日本");

        Assert.Equal("Grüße aus Köln 日本", await TestRepo.RunAsync(repo, "log", "-1", "--format=%s"));
    }

    [Fact]
    public async Task Output_above_the_limit_stops_git()
    {
        var repo = await TestRepo.CreateAsync(_temp.Path);
        const string endless = "!while echo line; do :; done";
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));

        await Assert.ThrowsAsync<GitOutputTooLargeException>(
            () => Git.RunAsync(repo, ["-c", $"alias.endless={endless}", "endless"], timeout.Token, maxOutput: 100_000));
    }

    [Fact]
    public async Task Output_within_the_limit_comes_back_whole()
    {
        var repo = await TestRepo.CreateAsync(_temp.Path);

        var result = await Git.RunAsync(repo, ["log", "--format=%s"], TestContext.Current.CancellationToken, maxOutput: 100_000);

        Assert.Equal("add readme\n", result.Output);
    }

    [Fact]
    public async Task Large_output_on_both_streams_does_not_block()
    {
        var repo = await TestRepo.CreateAsync(_temp.Path);
        const string script = "!i=0; while [ $i -lt 8000 ]; do echo out-line-$i; echo err-line-$i >&2; i=$((i+1)); done";

        var result = await Git.RunAsync(repo, ["-c", $"alias.noise={script}", "noise"], TestContext.Current.CancellationToken);

        Assert.Equal(8000, result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Equal(8000, result.Error.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public async Task Cancel_kills_the_whole_process_tree()
    {
        var repo = await TestRepo.CreateAsync(_temp.Path);
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        var started = DateTime.UtcNow;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Git.RunAsync(repo, ["-c", "alias.hang=!sleep 60", "hang"], cancel.Token));

        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task Inherited_git_environment_does_not_redirect_commands()
    {
        var repo = await TestRepo.CreateAsync(_temp.Path, "a");
        var other = await TestRepo.CreateAsync(_temp.Path, "b");
        var original = Environment.GetEnvironmentVariable("GIT_DIR");
        Environment.SetEnvironmentVariable("GIT_DIR", Path.Combine(other, ".git"));
        try
        {
            var gitDir = await TestRepo.RunAsync(repo, "rev-parse", "--git-dir");

            Assert.Equal(".git", gitDir);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GIT_DIR", original);
        }
    }

    [Fact]
    public async Task Background_helper_survives_a_successful_call()
    {
        var repo = await TestRepo.CreateAsync(_temp.Path);

        var result = await Git.RunAsync(
            repo, ["-c", "alias.helper=!(sleep 2; touch survived) >/dev/null 2>&1 & echo done", "helper"], TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
        await Wait.UntilAsync(() => File.Exists(Path.Combine(repo, "survived")));
    }

    [Fact]
    public async Task Cancel_works_when_a_background_child_holds_the_pipe()
    {
        var repo = await TestRepo.CreateAsync(_temp.Path);
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(1500));
        var child = TimeSpan.FromSeconds(60);
        var started = DateTime.UtcNow;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Git.RunAsync(repo, ["-c", $"alias.bg=!sleep {child.TotalSeconds} & echo done", "bg"], cancel.Token));

        // What counts is not waiting for the child, the kill of a tree alone takes seconds on a busy machine
        Assert.True(DateTime.UtcNow - started < child);
    }

    [Fact]
    public void Failure_message_hides_credentials_in_urls()
    {
        var result = new GitResult(128, "", "fatal: unable to access 'https://user:SECRETTOKEN@github.com/o/r/'");

        var exception = Assert.Throws<InvalidOperationException>(() => result.EnsureSuccess());

        Assert.DoesNotContain("SECRETTOKEN", exception.Message);
        Assert.Contains("github.com/o/r", exception.Message);
    }

    [Fact]
    public void Failure_message_hides_every_part_of_the_user_info()
    {
        var result = new GitResult(128, "", "fatal: 'https://u:TO@KEN@h.example/x'");

        var exception = Assert.Throws<InvalidOperationException>(() => result.EnsureSuccess());

        Assert.DoesNotContain("KEN", exception.Message);
    }

    [Theory]
    [InlineData(null, null, null, "ssh -o BatchMode=yes")]
    [InlineData("my-ssh", null, null, "my-ssh -o BatchMode=yes")]
    [InlineData(null, "configured-ssh", null, "")]
    [InlineData(null, null, "core.sshCommand=from-option", "")]
    public async Task Ssh_never_asks_when_the_call_may_contact_a_remote(
        string? fromEnvironment, string? fromConfig, string? fromOption, string expected)
    {
        var repo = await TestRepo.CreateAsync(_temp.Path);
        if (fromConfig is not null)
        {
            await TestRepo.RunAsync(repo, "config", "core.sshCommand", fromConfig);
        }

        string[] arguments = fromOption is null
            ? ["-c", "alias.showssh=!echo \"$GIT_SSH_COMMAND\"", "showssh"]
            : ["-c", fromOption, "-c", "alias.showssh=!echo \"$GIT_SSH_COMMAND\"", "showssh"];

        var result = await RunWithSshEnvironmentAsync(repo, arguments, fromEnvironment, contactsRemote: true);

        Assert.Equal(expected, result.Output.Trim());
    }

    [Fact]
    public async Task Ssh_is_left_alone_for_calls_that_do_not_contact_a_remote()
    {
        var repo = await TestRepo.CreateAsync(_temp.Path);

        var result = await RunWithSshEnvironmentAsync(repo, ["-c", "alias.showssh=!echo \"$GIT_SSH_COMMAND\"", "showssh"], null, contactsRemote: false);

        Assert.Equal("", result.Output.Trim());
    }

    private static async Task<GitResult> RunWithSshEnvironmentAsync(string repo, string[] arguments, string? sshCommand, bool contactsRemote)
    {
        var original = Environment.GetEnvironmentVariable("GIT_SSH_COMMAND");
        var originalSsh = Environment.GetEnvironmentVariable("GIT_SSH");
        Environment.SetEnvironmentVariable("GIT_SSH_COMMAND", sshCommand);
        Environment.SetEnvironmentVariable("GIT_SSH", null);
        try
        {
            return await Git.RunAsync(repo, arguments, CancellationToken.None, contactsRemote);
        }
        finally
        {
            Environment.SetEnvironmentVariable("GIT_SSH_COMMAND", original);
            Environment.SetEnvironmentVariable("GIT_SSH", originalSsh);
        }
    }

    [Theory]
    [InlineData(false, "1")]
    [InlineData(true, "")]
    public async Task Lazy_fetch_is_off_unless_the_call_may_contact_a_remote(bool contactsRemote, string expected)
    {
        var repo = await TestRepo.CreateAsync(_temp.Path);

        var result = await Git.RunAsync(repo, ["-c", "alias.showlazy=!echo \"$GIT_NO_LAZY_FETCH\"", "showlazy"], CancellationToken.None, contactsRemote);

        Assert.Equal(expected, result.Output.Trim());
    }

    [Fact]
    public async Task Argument_with_a_nul_character_is_refused()
    {
        var repo = await TestRepo.CreateAsync(_temp.Path);

        await Assert.ThrowsAsync<ArgumentException>(
            () => Git.RunAsync(repo, ["branch", "a\0b", "main"], CancellationToken.None));

        Assert.Equal("", await TestRepo.RunAsync(repo, "branch", "--list", "a"));
    }
}
