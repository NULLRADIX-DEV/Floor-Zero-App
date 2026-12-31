using System.Text.Json;

namespace FloorZero.Core.Guarding;

public enum Verdict { Deny, AskCeo, Allow }

public sealed record ToolRequest(string SessionId, string Tool, JsonElement Input, string WorkingDirectory)
{
    public PowerShellReading? PowerShell { get; init; }
}

public sealed record GuardDecision(Verdict Verdict, string Rule, string Reason)
{
    public IReadOnlyList<StandingKind> Kinds { get; init; } = [];
}

public sealed record GuardScope(string WorkFolder, IReadOnlyList<string> ExtraWritable, IReadOnlyList<string> BlockedFolders,
    IReadOnlyList<string> BlockedHosts, IReadOnlyList<string> ProtectedPaths, bool PlanPending, string? ReviewedCommit)
{
    public IReadOnlyList<string> BlockedServers { get; init; } = [];

    public IReadOnlyList<string> PublishServers { get; init; } = [];

    public IReadOnlyList<string> PublishPrograms { get; init; } = [];

    public bool ReadOnly { get; init; }
}

public interface IGuardRule
{
    GuardDecision? Check(ToolRequest request, GuardScope scope);
}

public enum ApprovalAnswer { Open, Granted, Refused }

public interface IApprovals
{
    Task<ApprovalAnswer> AskAsync(Guid sessionId, string callHash, string summary, IReadOnlyList<StandingKind> kinds, CancellationToken ct);
}
