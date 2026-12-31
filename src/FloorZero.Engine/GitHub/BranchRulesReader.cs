using System.Text.Json;
using FloorZero.Core;

namespace FloorZero.Engine.GitHub;

public sealed record RequiredCheck(string Name, bool ByActions);

public sealed record BranchRequirements(IReadOnlyList<RequiredCheck> Checks, bool UpToDate);

// Allowlists only: null when something could be skipped that no check name shows
public static class BranchRulesReader
{
    private const int PageSize = 100;
    private const int ActionsApp = 15368;
    private const int AnyApp = -1;

    private static readonly string[] AllowedRules =
        ["pull_request", "required_status_checks", "deletion", "non_fast_forward", "creation"];

    private static readonly string[] KnownProtection =
    [
        "url", "required_status_checks", "required_pull_request_reviews", "required_signatures", "enforce_admins", "required_linear_history",
        "allow_force_pushes", "allow_deletions", "block_creations", "required_conversation_resolution", "lock_branch", "allow_fork_syncing",
    ];

    private static readonly string[] MustBeOff =
        ["lock_branch", "required_signatures", "required_linear_history", "required_conversation_resolution"];

    public static BranchRequirements? FromRules(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array) return null;

        var checks = new List<RequiredCheck>();
        var upToDate = false;
        var rules = document.RootElement.EnumerateArray().ToList();
        if (rules.Count >= PageSize) return null;

        foreach (var rule in rules)
        {
            var type = rule.StringProperty("type");
            if (!AllowedRules.Contains(type)) return null;

            var parameters = rule.ObjectProperty("parameters");
            if (type == "pull_request" && parameters?.BoolProperty("required_review_thread_resolution") == true) return null;
            if (type != "required_status_checks") continue;

            if (parameters is not { } demands || !HasList(demands, "required_status_checks")) return null;
            upToDate |= demands.BoolProperty("strict_required_status_checks_policy") != false;
            if (!TryAdd(checks, demands.ArrayProperty("required_status_checks"), "integration_id")) return null;
        }

        return new BranchRequirements(checks, upToDate);
    }

    public static BranchRequirements? FromProtection(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.StringProperty("url") is null
            || root.EnumerateObject().Any(setting => !KnownProtection.Contains(setting.Name))
            || MustBeOff.Any(name => root.ObjectProperty(name) is { } setting && setting.BoolProperty("enabled") != false))
        {
            return null;
        }

        if (root.ObjectProperty("required_status_checks") is not { } demands) return new BranchRequirements([], false);

        var checks = new List<RequiredCheck>();
        if (!HasList(demands, "checks") && !HasList(demands, "contexts")) return null;
        if (!TryAdd(checks, demands.ArrayProperty("checks"), "app_id")) return null;
        // contexts repeats the names of checks without their app
        checks.AddRange(demands.ArrayProperty("contexts")
            .Select(context => context.GetString()!)
            .Where(name => checks.All(check => check.Name != name))
            .Select(name => new RequiredCheck(name, false))
            .ToList());
        return new BranchRequirements(checks, demands.BoolProperty("strict") != false);
    }

    // Methods every rule allows, null when no rule limits them
    public static IReadOnlyList<string>? MergeMethods(string json)
    {
        using var document = JsonDocument.Parse(json);
        IReadOnlyList<string>? allowed = null;
        foreach (var rule in document.RootElement.EnumerateArray())
        {
            if (rule.ObjectProperty("parameters") is not { } parameters || !HasList(parameters, "allowed_merge_methods")) continue;

            var own = parameters.ArrayProperty("allowed_merge_methods").Select(method => method.GetString()!).ToList();
            allowed = allowed is null ? own : [.. allowed.Intersect(own)];
        }

        return allowed;
    }

    private static bool HasList(JsonElement element, string name) =>
        element.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array;

    private static bool TryAdd(List<RequiredCheck> checks, IEnumerable<JsonElement> entries, string appField)
    {
        foreach (var entry in entries)
        {
            var name = entry.StringProperty("context") ?? throw new JsonException("context is missing");
            var app = entry.IntProperty(appField) ?? AnyApp;
            if (app is not (AnyApp or ActionsApp)) return false;
            checks.Add(new RequiredCheck(name, app == ActionsApp));
        }

        return true;
    }
}
