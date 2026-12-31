using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardTrackingRefTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("git update-ref refs/remotes/origin/main HEAD")]
    [InlineData("git update-ref -d refs/remotes/origin/main")]
    [InlineData("git update-ref REFS/Remotes/origin/main HEAD")]
    [InlineData("git update-ref \"$REF\" HEAD")]
    [InlineData("echo x | git update-ref --stdin")]
    [InlineData("git symbolic-ref refs/remotes/origin/HEAD refs/remotes/origin/main")]
    [InlineData("git symbolic-ref -d refs/remotes/origin/HEAD")]
    [InlineData("git fetch . main:refs/remotes/origin/main")]
    [InlineData("git fetch . main:remotes/origin/main")]
    [InlineData("git pull . main:refs/remotes/origin/main")]
    [InlineData("git fetch . \"main:$TARGET\"")]
    [InlineData("git fetch origin main:refs/remotes/upstream/main")]
    [InlineData("git fetch origin main:remotes/origin/main")]
    [InlineData("git fetch origin main:refs/remotes/origin/main x:refs/remotes/upstream/x")]
    [InlineData("git fetch --refmap=main:refs/remotes/upstream/main origin")]
    [InlineData("git fetch ./sub main:refs/remotes/sub/main")]
    [InlineData("echo 1 > .git/refs/remotes/origin/main")]
    [InlineData("cp tip .git/refs/remotes/origin/")]
    [InlineData("echo 1 >> .git/packed-refs")]
    [InlineData("git fetch -o origin . feature/x:refs/remotes/origin/feature/x")]
    [InlineData("git fetch --server-option origin . feature/x:refs/remotes/origin/feature/x")]
    [InlineData("git fetch --negotiation-tip origin . feature/x:refs/remotes/origin/feature/x")]
    [InlineData("git pull -o origin . feature/x:refs/remotes/origin/feature/x")]
    [InlineData("git fetch --depth 1 origin main:refs/remotes/origin/main")]
    public void Writing_a_tracking_ref_is_denied(string command) => AssertDecision(command, Verdict.Deny, "tracking");

    [Fact]
    public void Folder_with_the_name_of_the_remote_gets_no_tracking_ref()
    {
        Directory.CreateDirectory(Path.Combine(_world.Work, "sub"));

        AssertDecision("git fetch sub main:refs/remotes/sub/main", Verdict.Deny, "tracking");
    }

    [Fact]
    public void File_with_the_name_of_the_remote_gets_no_tracking_ref()
    {
        File.WriteAllText(Path.Combine(_world.Work, "bundle"), "x");

        AssertDecision("git fetch bundle main:refs/remotes/bundle/main", Verdict.Deny, "tracking");
    }

    [Theory]
    [InlineData("git remote set-url origin https://example.org/acme/other.git")]
    [InlineData("git remote rename origin old")]
    public void Changing_where_a_remote_points_asks_the_ceo(string command) => AssertDecision(command, Verdict.AskCeo, "tracking");

    [Theory]
    [InlineData("git fetch origin")]
    [InlineData("git pull origin main")]
    [InlineData("git fetch origin \"$BRANCH\"")]
    [InlineData("git symbolic-ref refs/remotes/origin/HEAD")]
    [InlineData("git symbolic-ref HEAD")]
    [InlineData("git update-ref refs/heads/side HEAD")]
    [InlineData("git fetch origin main:refs/remotes/origin/main")]
    [InlineData("git fetch origin +refs/heads/*:refs/remotes/origin/*")]
    [InlineData("git fetch --prune origin main:refs/remotes/origin/main")]
    [InlineData("git fetch -q --no-tags --depth=1 origin main:refs/remotes/origin/main")]
    [InlineData("cat .git/packed-refs")]
    [InlineData("git remote -v")]
    [InlineData("git remote add upstream https://example.org/acme/up.git")]
    [InlineData("git log refs/remotes/origin/main")]
    public void Everyday_git_work_passes(string command) => AssertDecision(command, Verdict.Allow, "default");

    [Theory]
    [InlineData("gh repo create acme/new --private --source . --push")]
    [InlineData("gh repo create acme/new --push=true --source=.")]
    [InlineData("git lfs push origin main")]
    [InlineData("git -C . lfs push --all origin")]
    [InlineData("git-lfs push origin main")]
    public void Push_that_is_not_read_is_denied(string command) => AssertDecision(command, Verdict.Deny, "unread");

    [Theory]
    [InlineData("gh repo create acme/new --private")]
    [InlineData("git lfs ls-files")]
    public void Creating_and_listing_passes(string command) => AssertDecision(command, Verdict.Allow, "default");

    private void AssertDecision(string command, Verdict verdict, string rule)
    {
        var decision = _world.Decide("Bash", command);

        Assert.Equal((verdict, rule), (decision.Verdict, decision.Rule));
    }
}
