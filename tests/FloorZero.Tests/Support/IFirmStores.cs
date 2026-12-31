using FloorZero.Core.Firm;

namespace FloorZero.Tests.Support;

public interface IFirmStores
{
    IOrders Orders { get; }
    ITopics Topics { get; }
    IMessages Messages { get; }
    IQuestions Questions { get; }
    IPlans Plans { get; }
    IProjects Projects { get; }
    IAlarm Alarm { get; }
    IFirmState State { get; }
}
