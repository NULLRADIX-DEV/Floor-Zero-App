namespace FloorZero.PowerShell;

// Parameters: *path or word, +path target, :value, -switch, ~name filter, then |alias, @position and >option of the Unix program
internal static class CmdletTable
{
    private const string Paths = "*Path@0 *LiteralPath|PSPath|LP ";
    private const string Item = Paths + "~Filter :Include :Exclude -Force :Credential ";
    private const string File = "*FilePath|Path@0 *LiteralPath|PSPath|LP ";
    private const string Content = ":Encoding :Stream -AsByteStream -NoNewline ";
    private const string Operators = "-EQ|IEQ -CEQ -NE|INE -CNE -GT|IGT -CGT -LT|ILT -CLT -GE|IGE -CGE -LE|ILE -CLE -Like|ILike -CLike -NotLike|INotLike -CNotLike -Match|IMatch -CMatch -NotMatch|INotMatch -CNotMatch -Contains|IContains -CContains -NotContains|INotContains -CNotContains -In|IIn -CIn -NotIn|INotIn -CNotIn -Is -IsNot";
    private const string Web = "*Uri@0 :OutFile>-o :InFile>-T :Method>-X :CustomMethod|CM>-X :Body>-d :Form>-d :Headers -UseBasicParsing :HttpVersion :WebSession :SessionVariable|SV :ContentType :UserAgent :ConnectionTimeoutSeconds|TimeoutSec :OperationTimeoutSeconds :MaximumRedirection :MaximumRetryCount :RetryIntervalSec -PassThru -Resume -SkipHttpErrorCheck -DisableKeepAlive -SkipHeaderValidation ";

    private const Trait PipedRead = Trait.FromPipe | Trait.Reads;
    private const Trait Lister = PipedRead | Trait.Lists | Trait.ReturnsPaths;

    public static readonly IReadOnlyList<CmdletParameter> Common = Parse("-Verbose|vb -Debug|db -WhatIf|wi -Confirm|cf :ErrorAction|ea :WarningAction|wa :InformationAction|infa :ProgressAction|proga :ErrorVariable|ev :WarningVariable|wv :InformationVariable|iv :OutVariable|ov :OutBuffer|ob :PipelineVariable|pv");

    private static readonly Dictionary<string, Cmdlet> Cmdlets = new[]
    {
        New("get-content", "cat", Item + Content + ":ReadCount :TotalCount|First|Head :Tail|Last :Delimiter -Wait -Raw", PipedRead),
        New("get-item", "cat", Item + ":Stream", Lister | Trait.TellsFolder),
        New("get-itemproperty", "cat", Item + ":Name@1", PipedRead | Trait.ReturnsPaths | Trait.TellsFolder),
        New("test-path", "cat", Item + ":PathType|Type -IsValid :OlderThan :NewerThan", PipedRead),
        New("resolve-path", "ls", Paths + "-Relative +RelativeBasePath -Force :Credential", Lister),
        New("convert-path", "ls", Paths + "-Force", PipedRead | Trait.ReturnsPaths),
        New("join-path", "echo", "*Path@0 *ChildPath@1 *AdditionalChildPath@2 -Resolve :Credential", PipedRead | Trait.TakesRest | Trait.JoinsPaths),
        New("split-path", "dirname", Paths + "-Qualifier -NoQualifier -Parent -Leaf -LeafBase -Extension -Resolve -IsAbsolute :Credential", PipedRead),
        New("get-filehash", "cat", Paths + ":InputStream :Algorithm@1", PipedRead),
        New("import-csv", "cat", Paths + ":Delimiter@1 -UseCulture :Header :Encoding", PipedRead),
        New("get-childitem", "ls", Paths + "~Filter@1 :Include :Exclude -Recurse|s|r>-R :Depth>-R -Force -Name :Attributes -FollowSymlink -Directory|ad -File|af -Hidden|ah|h -ReadOnly|ar -System|as", Lister),
        New("select-string", "grep", ":Pattern@0>-e *Path@1 *LiteralPath|PSPath|LP :InputObject :Culture -SimpleMatch -CaseSensitive -Quiet -List -NoEmphasis -Raw :Include :Exclude -NotMatch -AllMatches :Encoding :Context", PipedRead),
        New("set-content", "tee", Item + Content + ":Value@1 -PassThru", Trait.FromPipe),
        New("add-content", "tee", Item + Content + ":Value@1 -PassThru", Trait.FromPipe),
        New("clear-content", "tee", Item + ":Stream", Trait.FromPipe),
        New("out-file", "tee", File + ":Encoding@1 -Append -Force -NoClobber|NoOverwrite :Width -NoNewline :InputObject"),
        New("tee-object", "tee", File + "-Append :Encoding :Variable :InputObject"),
        New("export-csv", "tee", Paths + ":Delimiter@1 -Force -NoClobber|NoOverwrite :Encoding -Append -UseCulture -IncludeTypeInformation|ITI -NoTypeInformation|NTI :QuoteFields|QF :UseQuotes|UQ -NoHeader :InputObject"),
        New("copy-item", "cp", Paths + "+Destination@1 -Container -Force ~Filter :Include :Exclude -Recurse|r>-r -PassThru", Trait.FromPipe),
        New("move-item", "mv", Paths + "+Destination@1 -Force ~Filter :Include :Exclude -PassThru", Trait.FromPipe),
        New("rename-item", "mv", Paths + "+NewName@1 -Force -PassThru", Trait.FromPipe | Trait.Renames),
        New("remove-item", "rm", Item + "-Recurse|r :Stream", Trait.FromPipe),
        New("new-item", "touch", "*Path@0 :Name :ItemType|Type :Value|Target -Force", Trait.FromPipe | Trait.MakesEntry),
        New("mkdir", "mkdir", "*Path@0 -Force"),
        New("set-location", "cd", Paths + "-PassThru", PipedRead),
        New("push-location", "pushd", Paths + "-PassThru :StackName", Trait.FromPipe),
        New("pop-location", "popd", "-PassThru :StackName"),
        New("get-location", "pwd", string.Empty, Trait.Reads),
        New("invoke-webrequest", "curl", Web, Trait.FromPipe),
        New("invoke-restmethod", "curl", Web + "-FollowRelLink|FL :MaximumFollowRelLink|ML :ResponseHeadersVariable|RHV :StatusCodeVariable", Trait.FromPipe),
        New("expand-archive", "unzip", "*Path@0 *LiteralPath|PSPath :DestinationPath@1>-d -Force -PassThru", Trait.FromPipe),
        New("compress-archive", "tar", ":DestinationPath@1>-cf *Path@0 *LiteralPath|PSPath :CompressionLevel -Update -Force -PassThru", Trait.FromPipe),
        New("where-object", null, ":FilterScript|Property@0 :Value@1 :InputObject -Not " + Operators, Trait.Reads | Trait.PassesOn),
        New("foreach-object", null, ":Process|MemberName@0 :Begin :End :InputObject :RemainingScripts :Parallel :ThrottleLimit :TimeoutSeconds", Trait.TakesRest | Trait.RunsMembers),
        New("select-object", null, ":Property@0 :InputObject :ExcludeProperty :ExpandProperty -Unique -CaseInsensitive :Last :First :Skip :SkipLast -Wait :Index :SkipIndex", Trait.Reads | Trait.PassesOn | Trait.PicksProperties),
        New("sort-object", null, ":Property@0 -Stable -Descending -Unique :Top :Bottom :InputObject :Culture -CaseSensitive", Trait.Reads | Trait.PassesOn),
        New("group-object", null, ":Property@0 -NoElement -AsHashTable|AHT -AsString :InputObject :Culture -CaseSensitive", Trait.Reads),
        New("measure-object", null, ":Property@0 :InputObject -AllStats -StandardDeviation -Sum -Average -Maximum -Minimum -Line -Word -Character -IgnoreWhiteSpace", Trait.Reads),
        New("compare-object", null, ":ReferenceObject@0 :DifferenceObject@1 :SyncWindow :Property -ExcludeDifferent -IncludeEqual -PassThru :Culture -CaseSensitive", Trait.Reads),
        New("format-table", null, ":Property@0 -AutoSize -RepeatHeader -HideTableHeaders -Wrap :GroupBy :View -ShowError -DisplayError -Force :Expand :InputObject", Trait.Reads),
        New("format-list", null, ":Property@0 :GroupBy :View -ShowError -DisplayError -Force :Expand :InputObject", Trait.Reads),
        New("out-string", null, "-Stream :Width -NoNewline :InputObject", Trait.Reads),
        New("out-null", null, ":InputObject", Trait.Reads),
        New("convertto-json", null, ":InputObject@0 :Depth -Compress -EnumsAsStrings -AsArray :EscapeHandling", Trait.Reads),
        New("convertfrom-json", null, ":InputObject@0 -AsHashtable :Depth -NoEnumerate :DateKind", Trait.Reads),
        New("convertfrom-csv", null, ":InputObject@0 :Delimiter@1 -UseCulture :Header", Trait.Reads),
        New("get-date", null, ":Date@0 :UnixTimeSeconds :Year :Month :Day :Hour :Minute :Second :Millisecond :DisplayHint :UFormat :Format -AsUTC", Trait.Reads),
        New("get-process", null, ":Name|ProcessName@0 :Id|PID :InputObject -IncludeUserName -Module -FileVersionInfo|FV|FVI", Trait.Reads),
        New("write-output", "echo", "*InputObject@0 -NoEnumerate", Trait.Reads | Trait.TakesRest),
        New("write-host", "echo", "*Object@0 -NoNewline :Separator :ForegroundColor :BackgroundColor", Trait.Reads | Trait.TakesRest),
    }.ToDictionary(c => c.Name);

    // Cmdlets outside the table whose values are messages, never paths
    private static readonly HashSet<string> Messages = ["read-host", "write-warning", "write-error", "write-verbose", "write-debug", "write-information"];

    public static IEnumerable<Cmdlet> All => Cmdlets.Values;

    public static Cmdlet? Find(string fullName) => Cmdlets.GetValueOrDefault(fullName);

    public static bool TakesText(string fullName) => Messages.Contains(fullName);

    // PowerShell also takes the beginning of a parameter name
    public static bool MayNameVariable(string parameter) =>
        Common.Any(common => common.Name.EndsWith("Variable", StringComparison.Ordinal)
                             && common.Names.Any(name => name.StartsWith(parameter, StringComparison.OrdinalIgnoreCase)));

    private static Cmdlet New(string name, string? unix, string parameters, Trait traits = Trait.None) => new(name, unix, Parse(parameters), traits);

    private static List<CmdletParameter> Parse(string text) => [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(One)];

    private static CmdletParameter One(string text)
    {
        var option = text.Split('>');
        var position = option[0][1..].Split('@');
        return new CmdletParameter(
            text[0] switch { '*' => Role.Word, '+' => Role.Target, ':' => Role.Value, '~' => Role.Filter, _ => Role.Switch },
            position[0].Split('|'),
            position.Length > 1 ? int.Parse(position[1]) : null,
            option.Length > 1 ? option[1] : null);
    }
}
