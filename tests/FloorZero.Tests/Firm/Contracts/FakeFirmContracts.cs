using FloorZero.Tests.Support;

namespace FloorZero.Tests.Firm.Contracts;

public sealed class FakeOrdersTests : OrdersContract
{
    protected override IFirmStores Stores { get; } = new FakeFirm(TimeProvider.System);

    protected override IFirmSeed Seed => (FakeFirm)Stores;
}

public sealed class FakeTopicsTests : TopicsContract
{
    protected override IFirmStores Stores { get; } = new FakeFirm(TimeProvider.System);

    protected override IFirmSeed Seed => (FakeFirm)Stores;
}

public sealed class FakeMessagesTests : MessagesContract
{
    protected override IFirmStores Stores { get; } = new FakeFirm(TimeProvider.System);

    protected override IFirmSeed Seed => (FakeFirm)Stores;
}

public sealed class FakeQuestionsTests : QuestionsContract
{
    protected override IFirmStores Stores { get; } = new FakeFirm(TimeProvider.System);

    protected override IFirmSeed Seed => (FakeFirm)Stores;
}

public sealed class FakePlansTests : PlansContract
{
    protected override IFirmStores Stores { get; } = new FakeFirm(TimeProvider.System);

    protected override IFirmSeed Seed => (FakeFirm)Stores;
}

public sealed class FakeProjectsTests : ProjectsContract
{
    protected override IFirmStores Stores { get; } = new FakeFirm(TimeProvider.System);

    protected override IFirmSeed Seed => (FakeFirm)Stores;
}

public sealed class FakeAlarmTests : AlarmContract
{
    protected override IFirmStores Stores { get; } = new FakeFirm(TimeProvider.System);

    protected override IFirmSeed Seed => (FakeFirm)Stores;
}

public sealed class FakeStateTests : StateContract
{
    protected override IFirmStores Stores { get; } = new FakeFirm(TimeProvider.System);

    protected override IFirmSeed Seed => (FakeFirm)Stores;
}
