namespace FloorZero.Core.Sessions;

public enum ResumeAction { Skip, Continue, StartOver, Hold, StayHeld }

public sealed record ResumeStep(ResumeAction Action, string? Reason = null);
