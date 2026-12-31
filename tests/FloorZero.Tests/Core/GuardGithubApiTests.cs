using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardGithubApiTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    public static TheoryData<string, string> Commands() => new()
    {
        { "gh api graphql -F query=@merge.graphql", "unclear" },
        { "gh api graphql --input merge.json", "unclear" },
        { "gh api -X PATCH repos/o/r --input body.json", "unclear" },
        { "gh api graphql -f query='mutation { updateRepository(input: {repositoryId: \"x\", isPrivate: false}) { clientMutationId } }'", "unclear" },
        { "gh api graphql -f query='mutation { updateRef(input: {refId: \"x\", oid: \"y\", force: true}) { clientMutationId } }'", "unclear" },
        { "gh api graphql -f query='mutation { deleteRef(input: {refId: \"x\"}) { clientMutationId } }'", "unclear" },
        { "gh api graphql -f query='mutation { mergeBranch(input: {repositoryId: \"x\"}) { clientMutationId } }'", "unclear" },
        { "gh api graphql -f query='mutation { createCommitOnBranch(input: {}) { commit { oid } } }'", "unclear" },
        { "gh api graphql -f query='mutation { mergePullRequest(input: {pullRequestId: \"x\"}) { clientMutationId } }'", "merge" },
        { "gh api graphql -f query='mutation { addComment(input: {subjectId: \"x\", body: \"y\"}) { clientMutationId } }'", "default" },
        { "gh api graphql -f query='mutation { addReaction(input: {subjectId: \"x\", content: THUMBS_UP}) { clientMutationId } }'", "default" },
        { "gh api graphql -f query='mutation { createIssue(input: {repositoryId: \"x\", title: \"y\"}) { clientMutationId } }'", "default" },
        { "gh api graphql -f query='query { viewer { login } }'", "default" },
        { "gh api https://api.github.com/repos/o/r/branches/main/protection -X PUT -f required_status_checks=null", "protection" },
        { "gh api https://api.github.com/graphql -f query='mutation { mergePullRequest(input: {pullRequestId: \"x\"}) { clientMutationId } }'", "merge" },
        { "gh api https://api.github.com/repos/o/r/pulls", "default" },
        { "curl -X PATCH -d '{\"private\":false}' https://api.github.com/repos/o/r", "unclear" },
        { "curl -X POST https://api.github.com/graphql -d @merge.json", "unclear" },
        { "wget --post-data=x https://api.github.com/repos/o/r", "unclear" },
        { "curl -s https://api.github.com/repos/o/r", "default" },
    };

    [Theory]
    [MemberData(nameof(Commands))]
    public void Github_api_write_is_read(string command, string rule) => GuardAssert.Rule(_world, "Bash", command, rule);

    [Fact]
    public void Writing_graphql_names_the_gh_subcommand() =>
        GuardAssert.Hint(_world, "gh api graphql --input merge.json", "gh pr");
}
