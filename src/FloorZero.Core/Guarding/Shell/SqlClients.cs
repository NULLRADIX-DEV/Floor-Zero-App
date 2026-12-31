using System.Text.RegularExpressions;

namespace FloorZero.Core.Guarding;

internal static partial class SqlClients
{
    private static readonly HashSet<string> Admins = ["mysqladmin", "mariadb-admin"];
    // Its whole purpose is to drop
    private const string DropDb = "dropdb";

    private static readonly HashSet<string> Names = [.. Admins, DropDb, "mysql", "mariadb", "psql", "sqlite3", "sqlcmd"];

    public static bool IsClient(string name) => Names.Contains(name);

    public static bool Drops(ShellCall call, ShellFindings findings) =>
        call.Name == DropDb
        || Admins.Contains(call.Name) && DropsDatabase(call, findings)
        || call.Arguments.Any(a => Destructive().IsMatch(a.Text))
        || call.Input is not null && Destructive().IsMatch(call.Input)
        || call.Piped is not null && Destructive().IsMatch(call.Piped)
        || (call.Piped is not null || call.Arguments.Any(a => a.Dynamic)) && findings.Texts.Any(t => Destructive().IsMatch(t));

    private static bool DropsDatabase(ShellCall call, ShellFindings findings) =>
        call.Arguments.Any(a => MeansDrop(a.Text))
        || call.Arguments.Any(a => a.Dynamic && a.Text.StartsWith('$')) && findings.Texts.Any(t => MeansDrop(t[(t.IndexOf('=') + 1)..]));

    private static bool MeansDrop(string word) => word.Length > 1 && "drop".StartsWith(word, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"\b(DROP(\s|/\*([^*]|\*+[^*/])*\*+/|(--|#)[^\n]*\n)+(DATABASE|SCHEMA|TABLE)|TRUNCATE)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, matchTimeoutMilliseconds: 2000)]
    private static partial Regex Destructive();
}
