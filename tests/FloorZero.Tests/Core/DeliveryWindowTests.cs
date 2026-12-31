using FloorZero.Core.Events;

namespace FloorZero.Tests.Core;

public sealed class DeliveryWindowTests
{
    private static readonly DateTime Start = new(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);

    private static DeliveryWindow Window(long highest = 10) => new(TimeSpan.FromSeconds(60), Start, highest);

    [Fact]
    public void Id_is_delivered_once()
    {
        var window = Window();

        Assert.True(window.TryDeliver(11));
        Assert.False(window.TryDeliver(11));
    }

    [Fact]
    public void Asking_does_not_deliver()
    {
        var window = Window();

        Assert.True(window.IsNew(11));
        Assert.True(window.IsNew(11));
        Assert.True(window.TryDeliver(11));
        Assert.False(window.IsNew(11));
        Assert.False(window.IsNew(10));
    }

    [Fact]
    public void Id_at_or_below_the_start_is_ignored()
    {
        var window = Window();

        Assert.False(window.TryDeliver(10));
        Assert.False(window.TryDeliver(3));
    }

    [Fact]
    public void Smaller_id_arriving_later_is_delivered()
    {
        var window = Window();
        window.TryDeliver(13);
        window.Advance(Start.AddSeconds(1));

        Assert.True(window.TryDeliver(12));
    }

    [Fact]
    public void Floor_stays_while_the_window_is_open()
    {
        var window = Window();
        window.TryDeliver(13);
        window.Advance(Start.AddSeconds(59));

        Assert.Equal(10, window.Floor);
    }

    [Fact]
    public void Floor_moves_to_the_highest_id_of_sixty_seconds_ago()
    {
        var window = Window();
        window.TryDeliver(13);
        window.Advance(Start.AddSeconds(30));
        window.TryDeliver(15);
        window.Advance(Start.AddSeconds(90));

        Assert.Equal(13, window.Floor);
        Assert.False(window.TryDeliver(12));
        Assert.True(window.TryDeliver(14));
    }

    [Fact]
    public void Start_with_delivered_ids_still_delivers_the_missing_ones_below_them()
    {
        var window = new DeliveryWindow(TimeSpan.FromSeconds(60), Start, 5, [7, 8]);

        Assert.True(window.TryDeliver(6));
        Assert.False(window.TryDeliver(7));
        Assert.False(window.TryDeliver(8));
        Assert.False(window.TryDeliver(5));
        Assert.True(window.TryDeliver(9));
    }

    [Fact]
    public void Start_with_delivered_ids_moves_the_floor_to_the_highest_of_them()
    {
        var window = new DeliveryWindow(TimeSpan.FromSeconds(60), Start, 5, [7, 8]);
        window.Advance(Start.AddSeconds(30));
        window.Advance(Start.AddSeconds(61));

        Assert.Equal(8, window.Floor);
    }

    [Fact]
    public void Delivered_ids_are_forgotten_once_the_floor_passes_them()
    {
        var window = Window();
        window.TryDeliver(11);
        window.TryDeliver(12);
        window.Advance(Start.AddSeconds(30));
        Assert.Equal(2, window.Remembered);

        window.Advance(Start.AddSeconds(100));

        Assert.Equal(0, window.Remembered);
    }

    [Fact]
    public void Delivered_ids_below_the_floor_are_forgotten_but_never_delivered_again()
    {
        var window = Window();
        window.TryDeliver(11);
        window.Advance(Start.AddSeconds(30));
        window.Advance(Start.AddSeconds(100));

        Assert.Equal(11, window.Floor);
        Assert.False(window.TryDeliver(11));
    }
}
