using System.Text.Json;
using FloorZero.Core.Events;
using FloorZero.Core;

namespace FloorZero.Engine.Claude;

internal static class RateLimitReader
{
    private const double MaxUnixSeconds = 253_402_300_799;
    private const string Rejected = "rejected";

    public static IReadOnlyList<ClaudeEvent> Read(JsonElement info)
    {
        var overage = info.BoolProperty("isUsingOverage") == true || info.BoolProperty("overageInUse") == true;
        var named = info.StringProperty("rateLimitType");
        var top = new LimitReported(
            info.StringProperty("status") ?? "", ResetTime(info), Utilization(info), named, overage);
        var windows = info.ObjectProperty("unifiedWindows")?.EnumerateObject()
            .Where(window => window.Value.ValueKind == JsonValueKind.Object)
            .Select(window =>
            {
                var own = new LimitReported(
                    window.Value.StringProperty("status") ?? "", ResetTime(window.Value), Utilization(window.Value), window.Name);
                return window.Name == named ? Merge(top, own) : own;
            })
            .ToList() ?? [];

        if (windows.Count == 0)
        {
            return [top];
        }

        var listed = windows.Any(window => window.Window == named);
        var saysSomething = named is not null || top.Status == Rejected || top.UsesOverage;
        return !listed && saysSomething ? [.. windows, top] : [.. windows];
    }

    private static LimitReported Merge(LimitReported top, LimitReported own)
    {
        var rejected = top.Status == Rejected || own.Status == Rejected;
        return own with
        {
            Status = rejected ? Rejected : own.Status is "" ? top.Status : own.Status,
            ResetsAt = (rejected || top.UsesOverage) && top.ResetsAt > own.ResetsAt ? top.ResetsAt : own.ResetsAt ?? top.ResetsAt,
            Utilization = own.Utilization ?? top.Utilization,
            UsesOverage = top.UsesOverage,
        };
    }

    private static double? Utilization(JsonElement element) =>
        element.NumberProperty("utilization") is { } utilization ? Math.Clamp(utilization, 0, 1) : null;

    private static DateTimeOffset? ResetTime(JsonElement element) =>
        element.NumberProperty("resetsAt") is { } seconds and > 0 and <= MaxUnixSeconds
            ? DateTimeOffset.FromUnixTimeSeconds((long)seconds)
            : null;
}
