using FloorZero.Core.Firm;
using FloorZero.Tests.Support;
using static FloorZero.Tests.Support.FirmSamples;

namespace FloorZero.Tests.Firm;

public sealed class ReviewRulesTests
{
    private static readonly Order Work = Order(FirmSamples.Topic(), OrderState.InReview) with { Commit = Commit };

    private static (ReviewStanding Standing, Order? Review) Of(params Order[] reviews) =>
        ReviewState.Of(ReviewCheck.Runs, Work, reviews, default);

    [Fact]
    public void No_review_is_missing() => Assert.Equal((ReviewStanding.Missing, null), Of());

    [Theory]
    [InlineData(null, ReviewStanding.Open)]
    [InlineData(ReviewVerdict.Passed, ReviewStanding.Passed)]
    [InlineData(ReviewVerdict.Changes, ReviewStanding.Changes)]
    public void Standing_follows_the_verdict(ReviewVerdict? verdict, ReviewStanding standing)
    {
        var review = Review(Work, ReviewCheck.Runs, verdict);

        Assert.Equal((standing, review), Of(review));
    }

    [Fact]
    public void Review_of_the_other_check_does_not_count() =>
        Assert.Equal(ReviewStanding.Missing, Of(Review(Work, ReviewCheck.Logic, ReviewVerdict.Passed)).Standing);

    [Fact]
    public void Verdict_for_an_older_commit_does_not_count() =>
        Assert.Equal(ReviewStanding.Missing,
            Of(Review(Work, ReviewCheck.Runs, ReviewVerdict.Passed, commit: new string('2', 40))).Standing);

    [Fact]
    public void Cancelled_review_is_opened_again() =>
        Assert.Equal(ReviewStanding.Missing, Of(Review(Work, ReviewCheck.Runs) with { State = OrderState.Cancelled }).Standing);

    [Fact]
    public void Review_finished_without_a_verdict_is_opened_again() =>
        Assert.Equal(ReviewStanding.Missing, Of(Review(Work, ReviewCheck.Runs) with { State = OrderState.Done }).Standing);

    [Fact]
    public void Newest_review_of_a_check_counts()
    {
        var old = Review(Work, ReviewCheck.Runs, ReviewVerdict.Changes) with { CreatedAt = Now.AddHours(-1) };
        var newest = Review(Work, ReviewCheck.Runs, ReviewVerdict.Passed);

        Assert.Equal((ReviewStanding.Passed, newest), Of(newest, old));
        Assert.Equal((ReviewStanding.Passed, newest), Of(old, newest));
    }

    private static readonly IReadOnlyList<Person> Team = FirmSamples.Team();

    private static Guid Id(string role) => Team.Single(p => p.Role == role).Id;

    private static HashSet<Guid> Ids(params string[] roles) => [.. roles.Select(Id)];

    private static string? Choose(ReviewCheck check, string[] excluded, string[] busy) =>
        ReviewRules.Choose(check, Team, Ids(excluded), Ids(busy))?.Role;

    private static string[] AllBut(params string[] roles) => [.. Team.Select(p => p.Role).Except(roles)];

    [Theory]
    [InlineData(ReviewCheck.Runs, "tester")]
    [InlineData(ReviewCheck.Logic, "logic-reviewer")]
    public void Each_check_has_its_first_reviewer(ReviewCheck check, string role) => Assert.Equal(role, Choose(check, [], []));

    [Fact]
    public void Busy_tester_is_replaced() => Assert.Equal("logic-reviewer", Choose(ReviewCheck.Runs, [], ["tester"]));

    [Fact]
    public void Excluded_person_never_reviews()
    {
        Assert.Equal("logic-reviewer", Choose(ReviewCheck.Runs, ["tester"], []));
        Assert.Equal("allrounder", Choose(ReviewCheck.Runs, ["tester", "logic-reviewer"], []));
    }

    [Fact]
    public void Free_ones_come_first() =>
        Assert.Equal("backend", Choose(ReviewCheck.Runs, ["tester"], ["logic-reviewer", "allrounder"]));

    [Fact]
    public void All_busy_waits_for_the_first_one_not_excluded()
    {
        var everybody = AllBut();

        Assert.Equal("tester", Choose(ReviewCheck.Runs, [], everybody));
        Assert.Equal("logic-reviewer", Choose(ReviewCheck.Runs, ["tester"], everybody));
    }

    [Fact]
    public void Cto_and_manager_never_review() =>
        Assert.Null(Choose(ReviewCheck.Logic, AllBut("cto", "dev-manager"), []));

    [Fact]
    public void Nobody_left_gives_null() => Assert.Null(Choose(ReviewCheck.Runs, AllBut(), []));

    private static Dictionary<Guid, DateTimeOffset> Seen(params (Guid Device, int SecondsAgo)[] devices) =>
        devices.ToDictionary(d => d.Device, d => Now.AddSeconds(-d.SecondsAgo));

    [Fact]
    public void Device_here_wins_when_it_has_the_project() =>
        Assert.Equal(Here, DeviceChoice.For(Here, [Elsewhere, Here], Seen((Elsewhere, 0), (Here, 100))));

    [Fact]
    public void Device_seen_last_wins_otherwise()
    {
        var third = Guid.NewGuid();
        var never = Guid.NewGuid();

        Assert.Equal(third, DeviceChoice.For(Here, [never, Elsewhere, third], Seen((Elsewhere, 500), (third, 5))));
    }

    [Fact]
    public void Project_without_a_device_stays_here() => Assert.Equal(Here, DeviceChoice.For(Here, [], Seen()));

    [Fact]
    public void Same_time_of_two_reviews_is_decided_by_the_number()
    {
        var lower = Review(Work, ReviewCheck.Runs, ReviewVerdict.Changes) with { Number = 8 };
        var higher = Review(Work, ReviewCheck.Runs, ReviewVerdict.Passed) with { Number = 9 };

        Assert.Equal((ReviewStanding.Passed, higher), Of(lower, higher));
        Assert.Equal((ReviewStanding.Passed, higher), Of(higher, lower));
    }

    [Fact]
    public void Refuted_finding_gets_a_new_review()
    {
        var finding = Review(Work, ReviewCheck.Runs, ReviewVerdict.Changes) with { ChangedAt = Work.ChangedAt.AddSeconds(-1) };

        Assert.Equal((ReviewStanding.Missing, null), Of(finding));
        Assert.Equal((ReviewStanding.Missing, null), Of(finding with { ChangedAt = Work.ChangedAt }));
    }

    [Fact]
    public void Passed_check_is_not_repeated()
    {
        var passed = Review(Work, ReviewCheck.Runs, ReviewVerdict.Passed) with { ChangedAt = Work.ChangedAt.AddHours(-1) };

        Assert.Equal((ReviewStanding.Passed, passed), Of(passed));
    }

    [Fact]
    public void Review_of_somebody_elses_order_or_by_the_author_does_not_count()
    {
        var passed = Review(Work, ReviewCheck.Runs, ReviewVerdict.Passed);

        Assert.Equal(ReviewStanding.Missing, Of(passed with { ParentId = Guid.NewGuid() }).Standing);
        Assert.Equal(ReviewStanding.Missing, Of(passed with { PersonId = Work.PersonId }).Standing);
        Assert.Equal(ReviewStanding.Missing, Of(passed with { Kind = OrderKind.Work }).Standing);
    }

    [Fact]
    public void Word_after_a_passed_check_needs_a_new_review()
    {
        var passed = Review(Work, ReviewCheck.Runs, ReviewVerdict.Passed);
        ReviewStanding After(DateTimeOffset? word) => ReviewState.Of(ReviewCheck.Runs, Work, [passed], word).Standing;

        Assert.Equal(ReviewStanding.Passed, After(null));
        Assert.Equal(ReviewStanding.Passed, After(passed.CreatedAt.AddSeconds(-1)));
        Assert.Equal(ReviewStanding.Missing, After(passed.CreatedAt));
        // Said while the reviewer was at work, so he has not read it
        Assert.Equal(ReviewStanding.Missing, After(passed.ChangedAt.AddSeconds(-1)));
    }
}
