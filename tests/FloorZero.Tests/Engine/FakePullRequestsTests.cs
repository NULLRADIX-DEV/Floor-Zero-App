using FloorZero.Core.GitHub;
using FloorZero.Engine.GitHub;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class FakePullRequestsTests : IAsyncLifetime
{
    private const string Repo = "acme/shop";
    private const string Branch = "feature/cart";

    private readonly TempFolder _folder = new();
    private string _work = "";
    private string _bare = "";
    private FakePullRequests _pulls = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _work = await TestRepo.CreateAsync(_folder.Path);
        await TestRemote.AddAsync(_work, _folder.Path);
        _bare = Path.Combine(_folder.Path, "origin.git");
        _pulls = new FakePullRequests(_bare);
        await TestRepo.RunAsync(_work, "switch", "-c", Branch);
        await PushAsync("cart.txt", "one\n");
    }

    public ValueTask DisposeAsync()
    {
        _folder.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Opened_pull_request_shows_the_pushed_head()
    {
        var number = await _pulls.OpenAsync(Repo, Branch, "main");

        var pull = await ViewAsync(number);

        Assert.True(pull.Open);
        Assert.Equal((await HeadAsync(), Branch, "main", CheckState.None), (pull.Head, pull.HeadBranch, pull.BaseBranch, pull.Checks));
        Assert.Null(await _pulls.ViewAsync(Repo, number + 1, Ct));
        Assert.Null(await _pulls.ViewAsync("acme/docs", number, Ct));
    }

    [Fact]
    public async Task Push_moves_the_head()
    {
        var number = await _pulls.OpenAsync(Repo, Branch, "main");
        var old = await HeadAsync();

        await PushAsync("cart.txt", "two\n");

        Assert.Equal(await HeadAsync(), (await ViewAsync(number)).Head);
        Assert.Equal(MergeResult.Changed, (await _pulls.MergeAsync(Repo, number, old, false, Ct)).Result);
        Assert.Equal(0, _pulls.Merges);
    }

    [Fact]
    public async Task Merge_really_merges_and_is_counted()
    {
        var number = await _pulls.OpenAsync(Repo, Branch, "main");
        var head = await HeadAsync();

        Assert.Equal(MergeResult.Merged, (await _pulls.MergeAsync(Repo, number, head, false, Ct)).Result);
        Assert.Equal(MergeResult.Merged, (await _pulls.MergeAsync(Repo, number, head, false, Ct)).Result);

        Assert.Equal(1, _pulls.Merges);
        Assert.Equal("one", await TestRepo.RunAsync(_bare, "show", "main:cart.txt"));
        await PushAsync("cart.txt", "two\n");
        var pull = await ViewAsync(number);
        Assert.Equal((false, true, head), (pull.Open, pull.Merged, pull.Head));
    }

    [Fact]
    public async Task Conflicting_pull_request_is_not_merged()
    {
        var number = await _pulls.OpenAsync(Repo, Branch, "main");
        await TestRepo.RunAsync(_work, "switch", "main");
        await TestRepo.CommitFileAsync(_work, "cart.txt", "other\n", "add other cart");
        await TestRepo.RunAsync(_work, "push", "origin", "main");

        Assert.True((await ViewAsync(number)).Conflicts);
        Assert.Equal(MergeResult.Changed, (await _pulls.MergeAsync(Repo, number, (await ViewAsync(number)).Head, false, Ct)).Result);
    }

    [Theory]
    [InlineData(CheckState.Red)]
    [InlineData(CheckState.Pending)]
    [InlineData(CheckState.Green)]
    public async Task Checks_are_set(CheckState state)
    {
        var number = await _pulls.OpenAsync(Repo, Branch, "main");

        _pulls.SetChecks(number, state);
        var pull = await ViewAsync(number);

        Assert.Equal(state, pull.Checks);
        Assert.Equal(state == CheckState.Red, pull.RedChecks.Count > 0);
    }

    [Fact]
    public async Task Closed_pull_request_is_not_merged()
    {
        var number = await _pulls.OpenAsync(Repo, Branch, "main");

        _pulls.Close(number);

        Assert.False((await ViewAsync(number)).Open);
        Assert.Equal(MergeResult.Changed, (await _pulls.MergeAsync(Repo, number, await HeadAsync(), false, Ct)).Result);
        Assert.Equal(0, _pulls.Merges);
    }

    [Theory]
    [InlineData(MergeBlock.Review, false, MergeResult.Changed)]
    [InlineData(MergeBlock.Review, true, MergeResult.Merged)]
    [InlineData(MergeBlock.Other, true, MergeResult.Changed)]
    public async Task Block_is_set(MergeBlock block, bool pastReview, MergeResult result)
    {
        var number = await _pulls.OpenAsync(Repo, Branch, "main");

        _pulls.SetBlock(number, block);

        Assert.Equal(block, (await ViewAsync(number)).Block);
        Assert.Equal(result, (await _pulls.MergeAsync(Repo, number, await HeadAsync(), pastReview, Ct)).Result);
    }

    [Fact]
    public async Task Refused_merge_has_a_reason()
    {
        var number = await _pulls.OpenAsync(Repo, Branch, "main");

        _pulls.RefuseMerge(number);
        var outcome = await _pulls.MergeAsync(Repo, number, await HeadAsync(), false, Ct);

        Assert.Equal(MergeResult.Refused, outcome.Result);
        Assert.NotEmpty(outcome.Reason!);
        Assert.Equal(0, _pulls.Merges);
    }

    private async Task<PullRequest> ViewAsync(int number) => Assert.IsType<PullRequest>(await _pulls.ViewAsync(Repo, number, Ct));

    private Task<string> HeadAsync() => TestRepo.RunAsync(_bare, "rev-parse", Branch);

    private async Task PushAsync(string file, string content)
    {
        await TestRepo.RunAsync(_work, "switch", Branch);
        await TestRepo.CommitFileAsync(_work, file, content, "change cart");
        await TestRepo.RunAsync(_work, "push", "origin", Branch);
    }
}
