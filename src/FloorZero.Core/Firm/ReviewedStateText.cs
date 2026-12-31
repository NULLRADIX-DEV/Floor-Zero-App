using System.Globalization;

namespace FloorZero.Core.Firm;

internal static class ReviewedStateText
{
    public static string Of(Order review, Order reviewed, Project? project)
    {
        var commit = OrderPlaceText.Known(review.Commit);
        var number = OrderPlaceText.Known(reviewed.PullRequest?.ToString(CultureInfo.InvariantCulture));
        var baseBranch = OrderPlaceText.Known(reviewed.BaseBranch);
        var state = string.Join('\n',
        [
            .. OrderPlaceText.ProjectLine(project),
            $"- Commit: `{commit}`. Er ist in deinem Arbeitsordner ausgecheckt.",
            $"- Pull Request: {number}, von `{OrderPlaceText.Known(reviewed.Branch)}` nach `{baseBranch}`",
            $"- Unterschied: `git diff origin/{baseBranch}...{commit}`",
        ]);
        return TextParts.Join("## Geprüfter Stand", state, Proof(reviewed.Proof));
    }

    private static string? Proof(string? proof) => string.IsNullOrWhiteSpace(proof)
        ? null
        : TextParts.Join("Das hat die Person als Beweis gemeldet. Prüf es nach:", TextParts.Block("beweis", proof));
}
