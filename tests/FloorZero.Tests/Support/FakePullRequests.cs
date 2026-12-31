using FloorZero.Core.GitHub;
using FloorZero.Engine;
using FloorZero.Engine.GitHub;

namespace FloorZero.Tests.Support;

public sealed class FakePullRequests(string bare) : IPullRequests
{
    private readonly List<Entry> _entries = [];

    public int Merges { get; private set; }

    public Task<int> OpenAsync(string repo, string headBranch, string baseBranch)
    {
        _entries.Add(new Entry(repo, headBranch, baseBranch));
        return Task.FromResult(_entries.Count);
    }

    public void SetChecks(int number, CheckState state) => _entries[number - 1].Checks = state;

    public void SetBlock(int number, MergeBlock block) => _entries[number - 1].Block = block;

    public void RefuseMerge(int number) => _entries[number - 1].Refuses = true;

    public void Close(int number) => _entries[number - 1].Closed = true;

    public async Task<PullRequest?> ViewAsync(string repo, int number, CancellationToken ct)
    {
        if (number < 1 || number > _entries.Count || _entries[number - 1].Repo != repo) return null;

        var entry = _entries[number - 1];
        var merged = entry.MergedHead is not null;
        var open = !merged && !entry.Closed;
        var head = entry.MergedHead ?? await CommitAsync(entry.HeadBranch, ct);
        var conflicts = open && (await MergeTreeAsync(entry, ct)).ExitCode != 0;
        IReadOnlyList<string> red = entry.Checks == CheckState.Red ? ["build"] : [];
        return new PullRequest(number, open, merged, false, head, entry.HeadBranch, false, entry.BaseBranch,
            entry.Checks, red, conflicts, false, false, entry.Block);
    }

    public async Task<MergeOutcome> MergeAsync(string repo, int number, string commit, bool pastReview, CancellationToken ct)
    {
        if (await ViewAsync(repo, number, ct) is not { } pull || pull.Head != commit) return new(MergeResult.Changed);
        if (pull.Merged) return new(MergeResult.Merged);
        var blocked = pull.Block == MergeBlock.Other || pull.Block == MergeBlock.Review && !pastReview;
        if (blocked || !pull.Open || pull.Conflicts || pull.Checks is CheckState.Red or CheckState.Pending) return new(MergeResult.Changed);

        var entry = _entries[number - 1];
        if (entry.Refuses) return new(MergeResult.Refused, "GitHub hat den PR nicht gemergt.");
        var tree = (await MergeTreeAsync(entry, ct)).EnsureSuccess().Lines[0];
        var previous = await CommitAsync(entry.BaseBranch, ct);
        var merge = await RunAsync(ct, "-c", "user.name=Fake GitHub", "-c", "user.email=github@example.org",
            "commit-tree", tree, "-p", previous, "-p", commit, "-m", $"merge pull request {number}");
        await RunAsync(ct, "update-ref", $"refs/heads/{entry.BaseBranch}", merge, previous);
        entry.MergedHead = commit;
        Merges++;
        return new(MergeResult.Merged);
    }

    private Task<GitResult> MergeTreeAsync(Entry entry, CancellationToken ct) =>
        Git.RunAsync(bare, ["merge-tree", "--write-tree", entry.BaseBranch, entry.HeadBranch], ct);

    private Task<string> CommitAsync(string branch, CancellationToken ct) => RunAsync(ct, "rev-parse", $"refs/heads/{branch}");

    private async Task<string> RunAsync(CancellationToken ct, params string[] arguments) =>
        (await Git.RunAsync(bare, arguments, ct)).EnsureSuccess().Output.Trim();

    private sealed class Entry(string repo, string headBranch, string baseBranch)
    {
        public string Repo => repo;
        public string HeadBranch => headBranch;
        public string BaseBranch => baseBranch;
        public CheckState Checks { get; set; }
        public bool Closed { get; set; }
        public MergeBlock Block { get; set; }
        public bool Refuses { get; set; }
        public string? MergedHead { get; set; }
    }
}
