using System.Text.Json;
using FloorZero.Host.App;
using FloorZero.Host.App.Contracts;
using FloorZero.Host.App.Live;

namespace FloorZero.Tests.App.Live;

public sealed class SectionDiffTests
{
    private readonly SectionDiff _diff = new();

    [Fact]
    public void Unchanged_item_is_not_sent()
    {
        AssertTaken([Alarm("a"), Alarm("b")], ["a", "b"], []);

        // Equal records with a list inside are not equal in C#
        AssertTaken([Alarm("a"), Alarm("b", "order 7")], ["b"], []);
        AssertTaken([Alarm("b", "order 7"), Alarm("a")], [], []);
    }

    [Fact]
    public void Gone_item_is_reported()
    {
        AssertTaken([Alarm("a"), Alarm("b")], ["a", "b"], []);

        AssertTaken([Alarm("b")], [], ["a"]);
        AssertTaken([Alarm("b")], [], []);
        AssertTaken([], [], ["b"]);
    }

    [Fact]
    public void Item_that_returns_is_sent_again()
    {
        AssertTaken([Alarm("a")], ["a"], []);
        AssertTaken([], [], ["a"]);

        AssertTaken([Alarm("a")], ["a"], []);
    }

    [Fact]
    public void Failed_comparison_forgets_no_change()
    {
        AssertTaken([Alarm("a"), Alarm("b")], ["a", "b"], []);

        Assert.Throws<JsonException>(() => _diff.Take([Alarm("a", "order 7"), new AlarmView("b", Open: true, Since: null, Unsaved: null!)]));

        AssertTaken([Alarm("a", "order 7"), Alarm("b")], ["a"], []);
    }

    private static AlarmView Alarm(string id, params string[] unsaved) => new(id, Open: true, Since: null, unsaved);

    private void AssertTaken(IReadOnlyList<ILiveItem> items, string[] changed, string[] gone)
    {
        var taken = _diff.Take(items);

        Assert.Equal(changed, taken.Changed.Select(item => item.Key));
        Assert.Equal(gone, taken.Gone);
    }
}
