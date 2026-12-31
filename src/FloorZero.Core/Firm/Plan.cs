namespace FloorZero.Core.Firm;

public enum PlanGate { None, Required, Approved }

// Approved: null until the CEO decides
public sealed record Plan(Guid Id, Guid TopicId, int Version, string Title, string Markdown, DateTimeOffset CreatedAt,
    bool? Approved);
