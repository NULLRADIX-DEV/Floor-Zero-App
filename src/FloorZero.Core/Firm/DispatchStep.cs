namespace FloorZero.Core.Firm;

public abstract record DispatchStep;

// Also after a crash
public sealed record StartOrder(Guid OrderId) : DispatchStep;

// Its order is not in review with its commit any more
public sealed record CancelReview(Guid OrderId) : DispatchStep;

// Back to waiting
public sealed record RequeueOrder(Guid OrderId) : DispatchStep;

public sealed record ParkOrder(Guid OrderId, ParkReason Reason) : DispatchStep;

public sealed record OpenReview(Guid OrderId, ReviewCheck Check) : DispatchStep;

public sealed record SendBack(Guid OrderId, IReadOnlyList<Guid> ReviewIds) : DispatchStep;

public sealed record MergeOrder(Guid OrderId) : DispatchStep;

public sealed record WakeTopic(Guid TopicId) : DispatchStep;

// From a device that is silent
public sealed record TakeTopic(Guid TopicId) : DispatchStep;

// Budget used up
public sealed record HoldTopic(Guid TopicId) : DispatchStep;
