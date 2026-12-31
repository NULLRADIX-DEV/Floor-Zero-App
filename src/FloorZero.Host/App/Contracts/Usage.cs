namespace FloorZero.Host.App.Contracts;

public sealed record UsageRow(string Label, decimal CostUsd);

public sealed record UsageOverview(decimal TotalUsd, IReadOnlyList<UsageRow> Orders);
