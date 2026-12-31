using FloorZero.PowerShell;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.PowerShell;

public sealed class CmdletTableTests : IDisposable
{
    private static readonly string[] Writers = ["tee", "cp", "mv", "rm", "touch", "mkdir", "unzip", "tar", "ln"];

    private static readonly Dictionary<string, string> Writes = new()
    {
        ["set-content"] = "Set-Content ..\\guard\\x y",
        ["add-content"] = "Add-Content ..\\guard\\x y",
        ["clear-content"] = "Clear-Content ..\\guard\\x",
        ["out-file"] = "Out-File ..\\guard\\x",
        ["tee-object"] = "Tee-Object -FilePath ..\\guard\\x",
        ["export-csv"] = "Export-Csv ..\\guard\\x",
        ["copy-item"] = "Copy-Item a ..\\guard\\x",
        ["move-item"] = "Move-Item a ..\\guard\\x",
        ["rename-item"] = "Rename-Item ..\\guard\\x y",
        ["remove-item"] = "Remove-Item ..\\guard\\x",
        ["new-item"] = "New-Item ..\\guard\\x",
        ["mkdir"] = "mkdir ..\\guard\\x",
        ["invoke-webrequest"] = "Invoke-WebRequest https://example.org -OutFile ..\\guard\\x",
        ["invoke-restmethod"] = "Invoke-RestMethod https://example.org -OutFile ..\\guard\\x",
        ["expand-archive"] = "Expand-Archive a.zip ..\\guard",
        ["compress-archive"] = "Compress-Archive a ..\\guard\\a.zip",
    };

    // What a cmdlet needs beside the path so that it is read
    private static readonly Dictionary<string, string> Extras = new()
    {
        ["join-path"] = "-Resolve",
        ["split-path"] = "-Resolve",
        ["select-string"] = "-Pattern x",
        ["compress-archive"] = "-DestinationPath a.zip",
    };

    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    public static TheoryData<string> WritingCmdlets() => [.. Writes.Values];

    [Theory]
    [MemberData(nameof(WritingCmdlets))]
    public void Writing_cmdlet_is_stopped_at_the_guard_folder(string command)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.Equal("guard", _world.Decide("PowerShell", command).Rule);
    }

    [Fact]
    public void Every_writing_cmdlet_has_a_row() =>
        Assert.All(CmdletTable.All.Where(cmdlet => cmdlet.Unix is { } unix && Writers.Contains(unix)), cmdlet => Assert.Contains(cmdlet.Name, Writes.Keys));

    // A fixed list: the rows below come from the table and would vanish with a lost program
    [Fact]
    public void Only_these_cmdlets_touch_no_path() =>
        Assert.Equal(
            ["compare-object", "convertfrom-csv", "convertfrom-json", "convertto-json", "foreach-object", "format-list", "format-table",
                "get-date", "get-process", "group-object", "measure-object", "out-null", "out-string", "select-object", "sort-object", "where-object"],
            CmdletTable.All.Where(cmdlet => cmdlet.Unix is null).Select(cmdlet => cmdlet.Name).Order(StringComparer.Ordinal));

    // Every parameter of the table that names a file or folder; write-* take texts, Uri an address
    public static TheoryData<string, string> PathParameters()
    {
        var data = new TheoryData<string, string>();
        foreach (var cmdlet in CmdletTable.All.Where(cmdlet => cmdlet.Unix is not (null or "pushd") && !cmdlet.Name.StartsWith("write-", StringComparison.Ordinal)))
        {
            foreach (var parameter in cmdlet.Parameters.Where(NamesPath))
                data.Add(cmdlet.Name, parameter.Name);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(PathParameters))]
    public void Path_parameter_is_stopped_at_the_blocked_folder(string cmdlet, string parameter)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");
        var source = CmdletTable.Find(cmdlet)!.Parameters.Single(p => p.Name == parameter).Role == Role.Target ? "a" : string.Empty;

        var command = $"{cmdlet} {source} {Extras.GetValueOrDefault(cmdlet)} -{parameter} ..\\blocked\\a";

        var decision = _world.Decide("PowerShell", command);
        Assert.True(decision.Rule == "blocked", $"{command} -> {decision.Rule}: {decision.Reason}");
    }

    private static bool NamesPath(CmdletParameter parameter) =>
        parameter.Role is Role.Word or Role.Target && parameter.Name != "Uri"
        || parameter.Option is not null && (parameter.Name.EndsWith("File", StringComparison.Ordinal) || parameter.Name.EndsWith("Path", StringComparison.Ordinal));
}
