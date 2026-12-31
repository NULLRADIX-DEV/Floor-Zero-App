using System.Text.Json.Serialization;

namespace FloorZero.Host.App.Contracts;

public sealed record ProjectView(Guid Id, string Name, string Remote, bool Paused, bool Here, int OpenOrders, DateTimeOffset? LastChange)
    : ILiveItem
{
    [JsonIgnore]
    public string Key => Id.ToString();
}

public sealed record ProjectDelivery(string? Workflow, string? Environment, bool AfterEveryChange);

public sealed record ChangeView(long OrderNumber, string Title, DateTimeOffset At);

public sealed record ProjectDetail(ProjectView Project, ProjectDelivery Delivery, IReadOnlyList<ChangeView> LastChanges, PreviewView? LastPreview);

public sealed record GetProjectRequest(Guid ProjectId);

public sealed record SaveProjectRequest(Guid ProjectId, ProjectDelivery Delivery);

public sealed record PauseProjectRequest(Guid ProjectId, bool Paused);
