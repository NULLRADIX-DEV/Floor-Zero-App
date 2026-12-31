namespace FloorZero.Core.GitHub;

public sealed record ReviewedState(string Commit, string Branch, string BaseBranch, DateTimeOffset WaitingSince);

public abstract record MergeAction;
public sealed record MergeDone : MergeAction;
public sealed record MergeWait : MergeAction;
public sealed record MergeNow(bool PastReview) : MergeAction;
public sealed record MergeSendBack(string Text) : MergeAction;
public sealed record MergeAskCeo(string Text) : MergeAction;

public static class MergeDecision
{
    private static readonly TimeSpan PendingLimit = TimeSpan.FromHours(2);
    private static readonly TimeSpan ChecksAppear = TimeSpan.FromMinutes(2);

    public static MergeAction For(ReviewedState reviewed, PullRequest? pull, DateTimeOffset now)
    {
        if (pull is null)
        {
            return new MergeAskCeo("Den gemeldeten PR gibt es auf GitHub nicht. Bitte prüfe das Repository.");
        }

        var name = $"PR #{pull.Number}";
        var age = now - reviewed.WaitingSince;
        return pull switch
        {
            { Merged: true } when pull.Head == reviewed.Commit => new MergeDone(),
            { Merged: true } => new MergeAskCeo($"{name} wurde mit einem ungeprüften Stand zusammengeführt. Bitte sieh ihn dir auf GitHub an."),
            { Open: false } => new MergeAskCeo($"{name} wurde ohne Merge geschlossen. Bitte öffne ihn wieder oder verwirf die Aufgabe."),
            _ when !IsReviewed(reviewed, pull) => new MergeSendBack(
                $"{name} passt nicht zum geprüften Stand (Commit, Branch, Ziel oder Fork). Lass den neuen Stand prüfen und melde ihn erneut."),
            { Draft: true } => new MergeSendBack($"{name} ist noch ein Entwurf. Markiere ihn als bereit und melde ihn erneut."),
            { Conflicts: true } => new MergeSendBack(
                $"{name} hat Konflikte. Hole den Branch {pull.BaseBranch} herein, löse sie und melde den neuen Stand."),
            { Behind: true } => new MergeSendBack(
                $"{name} ist nicht auf dem Stand von {pull.BaseBranch}. Hole den Branch {pull.BaseBranch} herein und melde den neuen Stand."),
            { Checks: CheckState.Red } => new MergeSendBack(
                $"{name} hat rote Checks: {string.Join(", ", pull.RedChecks)}. Behebe sie und melde den neuen Stand."),
            { AwaitsApproval: true } => new MergeAskCeo(
                $"{name}: GitHub wartet auf eine Freigabe für die Prüfungen. Bitte gib sie auf GitHub frei."),
            { Checks: CheckState.Pending } when age < PendingLimit => new MergeWait(),
            { Checks: CheckState.Pending } => new MergeAskCeo($"GitHub ist bei {name} seit über 2 Stunden nicht fertig. Bitte sieh auf GitHub nach."),
            { Checks: CheckState.None } when age < ChecksAppear => new MergeWait(),
            { Block: MergeBlock.Other } => new MergeAskCeo($"GitHub lässt den Merge von {name} nicht zu. Bitte prüfe die Regeln des Repositorys."),
            _ => new MergeNow(pull.Block == MergeBlock.Review),
        };
    }

    private static bool IsReviewed(ReviewedState reviewed, PullRequest pull) =>
        pull.Head == reviewed.Commit && pull.HeadBranch == reviewed.Branch && pull.BaseBranch == reviewed.BaseBranch && !pull.FromFork;
}
