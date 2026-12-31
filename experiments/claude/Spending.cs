using System.Globalization;
using System.Text.Json.Nodes;

namespace FloorZero.ClaudeExperiments;

internal static class Spending
{
    private const decimal LimitUsd = 4;
    // A killed process reports no cost
    private const decimal UnknownRunUsd = 0.10m;

    private static string Ledger => Path.Combine(Workspace.Root, "spending.log");

    private static string StopFile => Path.Combine(Workspace.Root, "STOP");

    public static void EnsureAllowed()
    {
        if (File.Exists(StopFile)) throw new InvalidOperationException($"stopped before: {File.ReadAllText(StopFile)}");
        if (Total() >= LimitUsd) throw new InvalidOperationException($"limit of {LimitUsd} USD reached");
    }

    public static void Record(string run, decimal? costUsd) =>
        File.AppendAllText(Ledger, string.Create(CultureInfo.InvariantCulture, $"{costUsd ?? UnknownRunUsd}\t{(costUsd is null ? "guess" : "seen")}\t{run}\n"));

    public static bool IsBeyondPlan(JsonNode frame)
    {
        if ((string?)frame["type"] != "rate_limit_event") return false;
        var info = frame["rate_limit_info"];
        return (string?)info?["status"] == "rejected" || IsTrue(info?["isUsingOverage"]) || IsTrue(info?["overageInUse"]);
    }

    public static void StopAll(string reason) => File.WriteAllText(StopFile, reason);

    private static bool IsTrue(JsonNode? node) => node is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;

    private static decimal Total() => File.Exists(Ledger)
        ? File.ReadLines(Ledger).Sum(line => decimal.Parse(line.Split('\t')[0], CultureInfo.InvariantCulture))
        : 0;
}
