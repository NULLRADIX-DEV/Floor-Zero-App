using FloorZero.Core.Events;
using FloorZero.Engine.Accounts;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Engine;

public sealed class SignedInAccountTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 30, 8, 0, 0, TimeSpan.Zero);

    private readonly ManualTimeProvider _time = new(Start);

    private static LimitReported Allowed(double utilization, string? window = null, DateTimeOffset? resetsAt = null) =>
        new("allowed", resetsAt, utilization, window);

    private static LimitReported Rejected(DateTimeOffset? resetsAt, string? window = null) => new("rejected", resetsAt, 1, window);

    private SignedInAccount Create(int? maxParallel = null) => new(new ClaudeAccount(Guid.NewGuid(), "main", "/accounts/main", maxParallel), _time);

    [Fact]
    public void Full_account_returns_after_reset()
    {
        var account = Create();
        account.Report(Rejected(Start.AddHours(1)));

        Assert.Null(account.TryLease());
        _time.Advance(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1));

        Assert.NotNull(account.TryLease());
    }

    [Fact]
    public void Full_without_reset_time_lasts_fifteen_minutes()
    {
        var account = Create();
        account.Report(Rejected(null));

        _time.Advance(TimeSpan.FromMinutes(14));
        Assert.Null(account.TryLease());
        _time.Advance(TimeSpan.FromMinutes(2));

        Assert.NotNull(account.TryLease());
    }

    [Fact]
    public void Refused_account_returns_after_fifteen_minutes()
    {
        var account = Create();
        var closed = 0;
        using var watching = account.Watch(() => closed++);
        account.ReportRefused();

        _time.Advance(TimeSpan.FromMinutes(14));
        Assert.Null(account.TryLease());
        _time.Advance(TimeSpan.FromMinutes(2));

        Assert.NotNull(account.TryLease());
        Assert.Equal(1, closed);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(120)]
    public void Limit_event_after_a_refusal_wins_with_its_time(int minutes)
    {
        var account = Create();
        account.ReportRefused();

        account.Report(Rejected(Start.AddMinutes(minutes), "five_hour"));

        Assert.Equal(Start.AddMinutes(minutes), account.StatusFor().ResetsAt);
    }

    [Fact]
    public void Refusal_leaves_the_time_of_an_earlier_limit_event()
    {
        var account = Create();
        account.Report(Rejected(Start.AddMinutes(5), "five_hour"));

        account.ReportRefused();

        Assert.Equal(Start.AddMinutes(5), account.StatusFor().ResetsAt);
    }

    [Fact]
    public void Event_that_says_there_is_room_does_not_open_a_refused_account()
    {
        var account = Create();
        account.ReportRefused();

        account.Report(Allowed(0.2, "five_hour"));

        Assert.Null(account.TryLease());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(5)]
    public void Account_closed_by_a_refusal_alone_is_only_guessed_full(int? resetMinutes)
    {
        var account = Create();
        account.ReportRefused();
        Assert.True(account.StatusFor().Guessed);

        account.Report(Rejected(resetMinutes is { } minutes ? Start.AddMinutes(minutes) : null, "five_hour"));

        Assert.False(account.StatusFor().Guessed);
    }

    [Fact]
    public void Highest_window_counts()
    {
        var account = Create();
        account.Report(Allowed(0.1, "five_hour"));
        account.Report(Allowed(0.9, "seven_day"));

        Assert.Equal(0.9, account.StatusFor().Utilization);
    }

    [Fact]
    public void Each_window_ends_at_its_own_reset()
    {
        var account = Create();
        account.Report(Rejected(Start.AddHours(1), "five_hour"));
        account.Report(Rejected(Start.AddDays(2), "seven_day"));

        _time.Advance(TimeSpan.FromHours(2));

        Assert.Null(account.TryLease());
        Assert.Equal(Start.AddDays(2), account.StatusFor().ResetsAt);
        _time.Advance(TimeSpan.FromDays(2));
        Assert.NotNull(account.TryLease());
    }

    [Fact]
    public void Later_report_of_a_window_replaces_the_earlier_one()
    {
        var account = Create();
        account.Report(Rejected(Start.AddHours(1), "five_hour"));

        account.Report(Allowed(0.3, "five_hour", Start.AddHours(5)));

        Assert.NotNull(account.TryLease());
    }

    [Fact]
    public void Overage_counts_as_full()
    {
        var account = Create();
        account.Report(new LimitReported("allowed", Start.AddHours(3), 0.4, "five_hour", UsesOverage: true));

        Assert.Null(account.TryLease());
        Assert.True(account.StatusFor().Full);
        _time.Advance(TimeSpan.FromHours(3) + TimeSpan.FromSeconds(1));
        Assert.NotNull(account.TryLease());
    }

    [Fact]
    public void Max_parallel_is_respected()
    {
        var account = Create(maxParallel: 1);

        var first = account.TryLease();

        Assert.NotNull(first);
        Assert.Null(account.TryLease());
        first.Dispose();
        Assert.NotNull(account.TryLease());
    }

    [Fact]
    public void No_limit_by_default()
    {
        var account = Create();

        var leases = Enumerable.Range(0, 20).Select(_ => account.TryLease()).ToList();

        Assert.All(leases, Assert.NotNull);
        Assert.Equal(20, account.StatusFor().Running);
    }

    [Fact]
    public void Lease_dispose_twice_counts_once()
    {
        var account = Create();
        var first = account.TryLease();
        using var second = account.TryLease();

        first!.Dispose();
        first.Dispose();

        Assert.Equal(1, account.StatusFor().Running);
    }

    [Fact]
    public void Disposed_watcher_is_not_called_again()
    {
        var account = Create();
        var calls = 0;
        var watcher = account.Watch(() => calls++);
        account.Report(new AccountUnusable("authentication_failed"));

        watcher.Dispose();
        account.Report(new AccountUnusable("authentication_failed"));

        Assert.Equal(1, calls);
    }

    [Fact]
    public void Second_window_keeps_the_account_full()
    {
        var account = Create();
        account.Report(Rejected(Start.AddHours(1), "five_hour"));

        account.Report(Allowed(0.4, "seven_day", Start.AddDays(3)));

        Assert.Null(account.TryLease());
        Assert.Equal(1, account.StatusFor().Utilization);
        Assert.Equal(Start.AddHours(1), account.StatusFor().ResetsAt);
    }

    [Fact]
    public void Unusable_account_stays_out_until_restored()
    {
        var account = Create();
        account.Report(new AccountUnusable("authentication_failed"));

        _time.Advance(TimeSpan.FromDays(30));

        Assert.Null(account.TryLease());
        Assert.Equal("authentication_failed", account.StatusFor().Unusable);
        account.Restore();
        Assert.Null(account.StatusFor().Unusable);
        Assert.NotNull(account.TryLease());
    }

    [Fact]
    public void Reset_is_empty_without_a_full_window()
    {
        Assert.Null(Create().StatusFor().ResetsAt);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Late_allowed_report_does_not_reopen_a_full_window(bool overage)
    {
        var account = Create();
        account.Report(new LimitReported(overage ? "allowed" : "rejected", Start.AddHours(2), 1, "five_hour", overage));

        account.Report(Allowed(0.99, "five_hour", Start.AddHours(2)));

        Assert.Null(account.TryLease());
        Assert.Equal(Start.AddHours(2), account.StatusFor().ResetsAt);
    }

    [Fact]
    public void Earlier_full_report_does_not_shorten_a_full_window()
    {
        var account = Create();
        account.Report(Rejected(Start.AddHours(5), "five_hour"));

        account.Report(Rejected(Start.AddHours(1), "five_hour"));

        Assert.Equal(Start.AddHours(5), account.StatusFor().ResetsAt);
    }

    [Fact]
    public void Report_with_a_later_reset_replaces_a_full_window()
    {
        var account = Create();
        account.Report(Rejected(Start.AddHours(1), "five_hour"));

        account.Report(Allowed(0.1, "five_hour", Start.AddHours(6)));

        Assert.NotNull(account.TryLease());
    }

    [Fact]
    public void Rejected_with_a_past_reset_counts_as_full_for_fifteen_minutes()
    {
        var account = Create();
        account.Report(Rejected(Start.AddSeconds(-30)));

        Assert.Null(account.TryLease());
        _time.Advance(TimeSpan.FromMinutes(14));
        Assert.Null(account.TryLease());
        _time.Advance(TimeSpan.FromMinutes(2));
        Assert.NotNull(account.TryLease());
    }

    [Fact]
    public void Full_opus_week_leaves_the_account_free_for_sonnet()
    {
        var account = Create();
        account.Report(Allowed(0.3, "five_hour"));

        account.Report(Rejected(Start.AddDays(2), "seven_day_opus"));

        Assert.Null(account.TryLease("opus"));
        Assert.True(account.StatusFor("opus").Full);
        Assert.Equal(Start.AddDays(2), account.StatusFor("opus").ResetsAt);
        var sonnet = account.StatusFor("sonnet");
        Assert.False(sonnet.Full);
        Assert.Null(sonnet.ResetsAt);
        Assert.Equal(0.3, sonnet.Utilization);
        Assert.Null(account.StatusFor("sonnet").ResetsAt);
        Assert.NotNull(account.TryLease("sonnet"));
    }

    [Fact]
    public void Without_a_model_every_window_counts()
    {
        var account = Create();

        account.Report(Rejected(Start.AddDays(2), "seven_day_opus"));

        Assert.Null(account.TryLease());
        Assert.True(account.StatusFor().Full);
        Assert.True(account.StatusFor().Full);
        Assert.Equal(Start.AddDays(2), account.StatusFor().ResetsAt);
    }

    [Fact]
    public void Weekly_window_closes_every_model()
    {
        var account = Create();

        account.Report(Rejected(Start.AddDays(2), "seven_day"));

        Assert.All(["opus", "sonnet", "haiku", "fable"], model => Assert.Null(account.TryLease(model)));
    }

    [Fact]
    public void Utilization_of_another_model_does_not_count()
    {
        var account = Create();
        account.Report(Allowed(0.9, "seven_day_opus"));
        account.Report(Allowed(0.5, "seven_day"));

        Assert.Equal(0.5, account.StatusFor("sonnet").Utilization);
    }

    [Fact]
    public void Refusal_closes_the_account_for_every_model()
    {
        var account = Create();
        account.Report(Rejected(Start.AddDays(2), "seven_day_opus"));

        account.ReportRefused("sonnet");

        Assert.True(account.StatusFor("sonnet").Guessed);
        Assert.Null(account.TryLease("haiku"));
        Assert.False(account.StatusFor("opus").Guessed);
    }

    [Fact]
    public void Refusal_of_a_model_that_is_already_full_guesses_nothing()
    {
        var account = Create();
        account.Report(Rejected(Start.AddDays(2), "seven_day_opus"));

        account.ReportRefused("opus");

        Assert.False(account.StatusFor("sonnet").Full);
    }

    [Theory]
    [InlineData("opus", false)]
    [InlineData("sonnet", true)]
    public void Only_a_limit_of_the_refused_model_replaces_the_guess(string refused, bool stays)
    {
        var account = Create();
        account.ReportRefused(refused);

        account.Report(Rejected(Start.AddDays(2), "seven_day_opus"));

        Assert.Equal(stays, account.StatusFor("haiku").Full);
    }

    [Theory]
    [InlineData("seven_day_opus")]
    [InlineData("seven_day_sonnet")]
    [InlineData("five_hour")]
    public void Overage_closes_the_account_for_every_model(string window)
    {
        var account = Create();

        account.Report(new LimitReported("allowed", Start.AddDays(2), 0.4, window, UsesOverage: true));

        Assert.All(["opus", "sonnet", "haiku", "default"], model => Assert.Null(account.TryLease(model)));
        Assert.All(["opus", "sonnet", "haiku", "default"], model => Assert.True(account.StatusFor(model).Guessed));
    }

    [Fact]
    public void Overage_after_a_rejection_with_the_same_reset_counts()
    {
        var account = Create();
        account.Report(Rejected(Start.AddDays(2), "seven_day_opus"));

        account.Report(new LimitReported("rejected", Start.AddDays(2), 1, "seven_day_opus", UsesOverage: true));

        Assert.Null(account.TryLease("sonnet"));
        Assert.False(account.StatusFor("opus").Guessed);
        Assert.True(account.StatusFor("sonnet").Guessed);
    }

    [Theory]
    [InlineData("default")]
    [InlineData("opusplan")]
    public void Unclear_model_stays_off_a_full_account_without_counting_as_confirmed(string model)
    {
        var account = Create();
        account.Report(Rejected(Start.AddDays(2), "seven_day_opus"));

        account.ReportRefused(model);

        Assert.Null(account.TryLease(model));
        Assert.True(account.StatusFor(model).Guessed);
        Assert.False(account.StatusFor("sonnet").Full);
    }

    [Theory]
    [InlineData("seven_day_sonnet")]
    [InlineData("seven_day_opus")]
    public void Each_refused_model_keeps_its_own_guess(string window)
    {
        var account = Create();
        account.ReportRefused("sonnet");
        account.ReportRefused("opus");

        account.Report(Rejected(Start.AddDays(2), window));

        Assert.True(account.StatusFor("haiku").Full);
    }

    private static LimitReported Overage(DateTimeOffset? resetsAt, string window = "five_hour") => new("allowed", resetsAt, 0.4, window, UsesOverage: true);

    [Theory]
    [InlineData(null)]
    [InlineData(-30)]
    public void Overage_without_a_reset_time_closes_for_a_day(int? resetSeconds)
    {
        var account = Create();
        account.Report(Overage(resetSeconds is { } seconds ? Start.AddSeconds(seconds) : null));

        _time.Advance(TimeSpan.FromHours(24) - TimeSpan.FromMinutes(1));
        Assert.Null(account.TryLease());
        _time.Advance(TimeSpan.FromMinutes(2));

        Assert.NotNull(account.TryLease());
    }

    [Theory]
    [InlineData("five_hour", false)]
    [InlineData("five_hour", true)]
    [InlineData("seven_day", true)]
    public void Later_line_with_a_reset_sets_the_time_of_an_overage_without_one(string window, bool overage)
    {
        var account = Create();
        account.Report(Overage(null));

        account.Report(new LimitReported("allowed", Start.AddHours(2), 0.4, window, overage));

        Assert.Equal(Start.AddHours(2), account.StatusFor().ResetsAt);
        _time.Advance(TimeSpan.FromHours(2) + TimeSpan.FromSeconds(1));
        Assert.NotNull(account.TryLease());
    }

    [Fact]
    public void Another_window_of_the_plan_leaves_the_time_of_an_overage()
    {
        var account = Create();
        account.Report(Overage(null));

        account.Report(Allowed(0.1, "seven_day", Start.AddHours(1)));

        Assert.Equal(Start.AddHours(24), account.StatusFor().ResetsAt);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(48)]
    public void Named_time_of_an_overage_stays_when_a_later_line_has_none(int hours)
    {
        var account = Create();
        account.Report(Overage(Start.AddHours(hours)));

        account.Report(Overage(null));

        Assert.Equal(Start.AddHours(hours), account.StatusFor().ResetsAt);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Status_says_that_overage_closed_the_account(bool overage)
    {
        var account = Create();

        account.Report(new LimitReported("rejected", Start.AddHours(1), 1, "five_hour", overage));

        Assert.Equal(overage, account.StatusFor().Overage);
        _time.Advance(TimeSpan.FromHours(2));
        Assert.False(account.StatusFor().Overage);
    }

    [Fact]
    public void Ended_rejection_confirms_nothing_beside_an_overage()
    {
        var account = Create();
        account.Report(Rejected(Start.AddHours(1), "five_hour"));
        account.Report(Overage(Start.AddDays(2), "seven_day"));

        _time.Advance(TimeSpan.FromHours(2));

        Assert.True(account.StatusFor().Guessed);
    }

    [Fact]
    public void Later_rejection_keeps_the_overage_of_its_window()
    {
        var account = Create();
        account.Report(Overage(Start.AddHours(1), "seven_day_opus"));

        account.Report(Rejected(Start.AddDays(2), "seven_day_opus"));

        Assert.Null(account.TryLease("sonnet"));
    }

    [Fact]
    public void Rejection_after_an_overage_confirms_the_account_as_full()
    {
        var account = Create();
        account.Report(Overage(Start.AddDays(2), "seven_day_opus"));

        account.Report(Rejected(Start.AddDays(2), "seven_day_opus"));

        Assert.False(account.StatusFor("opus").Guessed);
    }

    [Fact]
    public void Overage_replaces_the_guess_of_another_model()
    {
        var account = Create();
        account.ReportRefused("sonnet");
        account.Report(Overage(Start.AddMinutes(5), "seven_day_opus"));

        _time.Advance(TimeSpan.FromMinutes(6));

        Assert.NotNull(account.TryLease("sonnet"));
    }
}
