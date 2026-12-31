using System.Data.Common;
using FloorZero.Core.Firm;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Firm;

public sealed class FakeFirmTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Offline_firm_fails_like_a_lost_database_and_keeps_its_data()
    {
        var firm = new FakeFirm(new ManualTimeProvider());
        var alarm = Guid.NewGuid();
        await firm.Alarm.RaiseAsync(alarm, Guid.NewGuid(), Ct);

        firm.Offline = true;
        await Assert.ThrowsAnyAsync<DbException>(() => firm.Alarm.ReleaseAsync(Ct));
        await Assert.ThrowsAnyAsync<DbException>(() => firm.State.ReadAsync(Guid.NewGuid(), Ct));

        firm.Offline = false;
        Assert.Equal(AlarmState.Open, await firm.Alarm.FindAsync(alarm, Ct));
    }

    [Fact]
    public async Task Second_running_order_of_a_person_is_refused_like_by_the_database()
    {
        var firm = new FakeFirm(new ManualTimeProvider());
        var device = Guid.NewGuid();
        var person = (await firm.State.ReadAsync(device, Ct)).People[0];
        var topic = await firm.Topics.CreateAsync(new NewTopic("Warenkorb", person.Id, device, "Los.", PlanGate.None), Ct);
        var asked = new NewOrder(topic.Id, null, OrderKind.Work, OrderPlace.Worktree, null, null, device, person.Id, person.Id,
            "Warenkorb", "Los.", "Baue ihn.");
        var first = (await firm.Orders.CreateAsync(asked, Ct))!;
        var second = (await firm.Orders.CreateAsync(asked with { Title = "Kasse" }, Ct))!;
        await firm.Orders.ClaimAsync(first.Id, device, Guid.NewGuid(), Ct);
        await firm.Orders.ApplyAsync(first.Id, null, OrderState.Running, new OrderChange(OrderState.NeedsCeo), Ct);
        await firm.Orders.ClaimAsync(second.Id, device, Guid.NewGuid(), Ct);
        var again = new OrderChange(OrderState.Running) { Question = "Weiter?" };

        await Assert.ThrowsAnyAsync<DbException>(
            () => firm.Orders.ApplyAsync(first.Id, null, OrderState.NeedsCeo, again, Ct));

        Assert.Equal(OrderState.NeedsCeo, (await firm.Orders.FindAsync(first.Id, Ct))!.State);
        Assert.Empty(await firm.Questions.ListOpenAsync(Ct));
    }

    [Fact]
    public async Task Reopened_order_cannot_take_a_used_folder()
    {
        var firm = new FakeFirm(new ManualTimeProvider());
        var device = Guid.NewGuid();
        var people = (await firm.State.ReadAsync(device, Ct)).People;
        var topic = await firm.Topics.CreateAsync(new NewTopic("Warenkorb", people[0].Id, device, "Los.", PlanGate.None), Ct);
        var asked = new NewOrder(topic.Id, null, OrderKind.Work, OrderPlace.Folder, null, @"C:\work\shop", device, people[1].Id,
            people[0].Id, "Warenkorb", "Los.", "Baue ihn.");
        var first = (await firm.Orders.CreateAsync(asked, Ct))!;
        var second = (await firm.Orders.CreateAsync(asked with { PersonId = people[2].Id }, Ct))!;
        await firm.Orders.ClaimAsync(first.Id, device, Guid.NewGuid(), Ct);
        await firm.Orders.ApplyAsync(first.Id, null, OrderState.Running, new OrderChange(OrderState.Done), Ct);
        await firm.Orders.ClaimAsync(second.Id, device, Guid.NewGuid(), Ct);

        await Assert.ThrowsAnyAsync<DbException>(
            () => firm.Orders.ApplyAsync(first.Id, null, OrderState.Done, new OrderChange(OrderState.Waiting), Ct));

        Assert.Equal(OrderState.Done, (await firm.Orders.FindAsync(first.Id, Ct))!.State);
    }

    [Fact]
    public async Task Calls_do_not_overlap()
    {
        var clock = new SlowClock();
        var firm = new FakeFirm(clock);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => firm.Alarm.FindOpenAsync(Ct), Ct)));

        Assert.False(clock.Overlapped);
    }

    // The fake reads the clock inside each call, so staying here keeps a call open
    private sealed class SlowClock : TimeProvider
    {
        private int _inside;

        public bool Overlapped { get; private set; }

        public override DateTimeOffset GetUtcNow()
        {
            if (Interlocked.Increment(ref _inside) > 1) Overlapped = true;
            Thread.Sleep(20);
            Interlocked.Decrement(ref _inside);
            return DateTimeOffset.UnixEpoch;
        }
    }

    [Fact]
    public async Task Time_comes_from_the_given_clock()
    {
        var clock = new ManualTimeProvider();
        var firm = new FakeFirm(clock);
        var device = Guid.NewGuid();

        await firm.State.SeenAsync(device, "PC", Ct);
        clock.Advance(TimeSpan.FromMinutes(5));
        var snapshot = await firm.State.ReadAsync(device, Ct);

        Assert.Equal(TimeSpan.FromMinutes(5), snapshot.Now - snapshot.DevicesSeen[device]);
    }
}
