namespace FloorZero.Engine.Accounts;

public sealed record AccountStatus(
    double? Utilization, DateTimeOffset? ResetsAt, bool Full, int Running, string? Unusable = null, bool Guessed = false, bool Overage = false);
