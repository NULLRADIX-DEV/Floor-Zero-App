namespace FloorZero.Core.Firm;

public enum ReviewStanding { Missing, Open, Passed, Changes }

public static class ReviewState
{
    public static (ReviewStanding Standing, Order? Review) Of(ReviewCheck check, Order reviewed, IReadOnlyList<Order> reviews,
        DateTimeOffset? wordAt)
    {
        var newest = reviews
            .Where(r => r.Kind == OrderKind.Review && r.ParentId == reviewed.Id && r.PersonId != reviewed.PersonId
                && r.Check == check && r.Commit == reviewed.Commit && r.State != OrderState.Cancelled)
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Number)
            .FirstOrDefault();
        return newest switch
        {
            // What was said after the check has not been looked at
            { Verdict: ReviewVerdict.Passed } => wordAt is null || newest.CreatedAt > wordAt
                ? (ReviewStanding.Passed, newest)
                : (ReviewStanding.Missing, null),
            // An older finding was answered without a new commit and is looked at again
            { Verdict: ReviewVerdict.Changes } => newest.ChangedAt > reviewed.ChangedAt
                ? (ReviewStanding.Changes, newest)
                : (ReviewStanding.Missing, null),
            { } when !OrderFlow.IsFinished(newest.State) => (ReviewStanding.Open, newest),
            _ => (ReviewStanding.Missing, null),
        };
    }
}
