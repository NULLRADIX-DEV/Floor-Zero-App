using System.Text.Json.Serialization;

namespace FloorZero.Host.App.Contracts;

// Replaced: a newer version came before a decision
public enum PlanStage { WaitsForYou, Returned, Approved, Finished, Replaced }

public sealed record PlanView(Guid Id, long Number, Guid ChatId, IReadOnlyList<Guid> ProjectIds, string Title, int Version, PlanStage Stage,
    int Steps, int StepsDone, DateTimeOffset ChangedAt) : ILiveItem
{
    [JsonIgnore]
    public string Key => Id.ToString();
}

public sealed record PlanStepView(int Position, string Text, Guid? PersonId, WorkState? State, string? Deviation);

public sealed record PlanCommentView(int Block, string Quote, string Text, DateTimeOffset At);

public sealed record PlanDetail(PlanView Plan, string Markdown, IReadOnlyList<PlanStepView> Steps, IReadOnlyList<PlanCommentView> Comments);

public sealed record GetPlanRequest(Guid PlanId);

public sealed record CommentPlanRequest(Guid PlanId, int Version, int Block, string Quote, string Text);

public sealed record DecidePlanRequest(Guid PlanId, int Version, bool Approved, string? Reason);
