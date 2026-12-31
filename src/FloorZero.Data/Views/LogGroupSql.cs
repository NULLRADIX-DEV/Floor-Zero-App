using Dapper;
using FloorZero.Core.Activity;

namespace FloorZero.Data.Views;

// The rules of LogGroups as a condition on events
internal static class LogGroupSql
{
    public static string Condition(LogGroup group, DynamicParameters parameters)
    {
        parameters.Add("toolKind", LogGroups.ToolKind);
        return group switch
        {
            LogGroup.Work => ToolRows("NOT IN", LogGroups.Tools.Keys, parameters),
            LogGroup.Details =>
                $"(kind <> @toolKind AND NOT ({Any(EventRows(LogGroups.Kinds.Keys, LogGroups.KindPrefixes.Keys, parameters))}))",
            _ => $"({Any(Rows(group, parameters))})",
        };
    }

    // An empty list is left out: its subquery would keep the database from using an index
    private static IEnumerable<string> Rows(LogGroup group, DynamicParameters parameters)
    {
        var tools = Of(group, LogGroups.Tools);
        var rows = EventRows(Of(group, LogGroups.Kinds), Of(group, LogGroups.KindPrefixes), parameters);
        return tools.Length == 0 ? rows : rows.Prepend(ToolRows("IN", tools, parameters));
    }

    private static string[] Of(LogGroup group, IReadOnlyDictionary<string, LogGroup> names) =>
        names.Where(pair => pair.Value == group).Select(pair => pair.Key).ToArray();

    private static string ToolRows(string test, IEnumerable<string> tools, DynamicParameters parameters)
    {
        parameters.Add("tools", tools.ToArray());
        return $"(kind = @toolKind AND log_tool {test} @tools)";
    }

    private static List<string> EventRows(IEnumerable<string> kinds, IEnumerable<string> prefixes, DynamicParameters parameters)
    {
        var tests = prefixes.Select((prefix, index) =>
        {
            parameters.Add($"prefix{index}", prefix + "%");
            return $"kind LIKE @prefix{index}";
        }).ToList();
        var listed = kinds.ToArray();
        if (listed.Length == 0) return tests;

        parameters.Add("kinds", listed);
        tests.Add("kind IN @kinds");
        return tests;
    }

    private static string Any(IEnumerable<string> tests) => string.Join(" OR ", tests);
}
