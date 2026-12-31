using System.Text.Json;

namespace FloorZero.Tests.Support;

// Answers in the shape gh writes them, with invented names
public static class GhAnswers
{
    public static object Run(string name, string? conclusion, string status = "COMPLETED") =>
        new { __typename = "CheckRun", name, status, conclusion = conclusion ?? "" };

    public static object Job(string name, string? conclusion = "SUCCESS", string workflow = "ci") =>
        new { __typename = "CheckRun", name, status = "COMPLETED", conclusion, workflowName = workflow };

    public static object Workflow(string name, string? conclusion = "success", string status = "completed") =>
        new { name, status, conclusion };

    public static string Runs(params object[] runs) => JsonSerializer.Serialize(new { total_count = runs.Length, workflow_runs = runs });

    public static object Context(string context, string state) => new { __typename = "StatusContext", context, state };

    public static string Pull(object[]? checks = null, string state = "OPEN", string head = "abc", string mergeable = "MERGEABLE",
        string mergeState = "CLEAN", string review = "", bool draft = false, bool fork = false) => JsonSerializer.Serialize(new
        {
            number = 7,
            state,
            isDraft = draft,
            headRefOid = head,
            headRefName = "feature/cart",
            isCrossRepository = fork,
            baseRefName = "main",
            statusCheckRollup = checks ?? [],
            mergeable,
            mergeStateStatus = mergeState,
            reviewDecision = review,
        });

    public static string Rules(params string[] contexts) => JsonSerializer.Serialize(new object[]
    {
        new { type = "pull_request", parameters = new { required_approving_review_count = 1 } },
        new { type = "required_status_checks", parameters = new
        {
            strict_required_status_checks_policy = false,
            required_status_checks = contexts.Select(context => new { context }),
        } },
    });

    public static string Protection(params string[] contexts) => JsonSerializer.Serialize(new
    {
        url = "https://api.github.com/repos/acme/shop/branches/main/protection",
        required_status_checks = new { strict = false, contexts, checks = contexts.Select(context => new { context }) },
    });

    public static string Methods(bool merge = true, bool squash = true, bool rebase = true) =>
        JsonSerializer.Serialize(new { mergeCommitAllowed = merge, squashMergeAllowed = squash, rebaseMergeAllowed = rebase });
}
