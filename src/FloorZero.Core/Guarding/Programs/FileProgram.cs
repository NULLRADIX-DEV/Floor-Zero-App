namespace FloorZero.Core.Guarding;

internal enum Reach { Ignores, Reads, Filters, Writes, Displaces, CopiesTo, MovesTo, ChangesAfterFirst, Removes, Edits, Downloads, Archives, Extracts, Searches, Finds, Devices }

internal sealed record FileProgram(Reach Reach, OptionSet Options, string Outputs = "", string Inputs = "", string Recursive = "")
{
    public bool AlwaysRecursive { get; init; }

    public bool Lists { get; init; }

    public bool NamesOnly { get; init; }

    public string AtOptions { get; init; } = string.Empty;

    public string Scripts { get; init; } = string.Empty;

    public Func<List<ShellWord>, bool>? InPlace { get; init; }

    public string Prunes { get; init; } = string.Empty;

    public string CurrentWhen { get; init; } = string.Empty;

    public string CurrentUnless { get; init; } = string.Empty;

    public bool WritesTargets => Reach is not (Reach.Ignores or Reach.Reads or Reach.Filters or Reach.Searches or Reach.Finds or Reach.Downloads or Reach.Archives);

    public string[] OutputOptions => Words(Outputs);

    public string[] InputOptions => Words(Inputs);

    public string[] RecursiveOptions => Words(Recursive);

    public string[] ScriptOptions => Words(Scripts);

    public string[] AtFileOptions => Words(AtOptions);

    private static string[] Words(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}

internal static class FileProgramTable
{
    private const string Ignored = "true false sleep date whoami hostname pwd uname seq expr test [ clear";
    private const string Names = "echo printf basename dirname";
    private const string Readers = "cat head tail less more wc diff cmp file stat nl tac xxd strings md5sum sha1sum sha256sum type readlink realpath";
    private const string Copy = "-t --target-directory -S --suffix";

    private static readonly Dictionary<string, FileProgram> Programs = BuildPrograms();

    public static FileProgram? Find(string name) => Programs.GetValueOrDefault(name);

    private static bool SedInPlace(List<ShellWord> words) =>
        words.Any(w => w.Text.StartsWith("--in-place", StringComparison.Ordinal) || w.Text.Length > 1 && w.Text[0] == '-' && w.Text[1] != '-' && w.Text.Contains('i'));

    private static Dictionary<string, FileProgram> BuildPrograms()
    {
        var table = Ignored.Split(' ').ToDictionary(n => n, _ => new FileProgram(Reach.Ignores, OptionSet.Loose(string.Empty)));
        foreach (var name in Names.Split(' ')) table[name] = new FileProgram(Reach.Ignores, OptionSet.Loose(string.Empty)) { NamesOnly = true };
        foreach (var name in Readers.Split(' ')) table[name] = new FileProgram(Reach.Reads, OptionSet.Loose(name == "stat" ? "-c --format --printf" : string.Empty), Recursive: name == "diff" ? "-r --recursive" : string.Empty);
        foreach (var name in new[] { "ls", "dir" }) table[name] = new FileProgram(Reach.Reads, OptionSet.Loose(string.Empty), Recursive: "-R --recursive") { Lists = true };
        table["tree"] = new FileProgram(Reach.Reads, OptionSet.Loose("-L -P -I --filelimit --charset --timefmt --sort"), Recursive: "-R") { Lists = true, AlwaysRecursive = true };
        table["du"] = new FileProgram(Reach.Reads, OptionSet.Loose("-d --max-depth -B --block-size -t --threshold --exclude -X --exclude-from --time-style"), Recursive: "-R") { Lists = true, AlwaysRecursive = true };
        table["cut"] = new FileProgram(Reach.Reads, OptionSet.Loose("-d --delimiter -f --fields -b --bytes -c --characters --output-delimiter"));
        table["bat"] = new FileProgram(Reach.Reads, OptionSet.Loose("-r --line-range -l --language -H --highlight-line --theme --tabs --style --color --paging --terminal-width --wrap --pager -m --map-syntax"));
        table["jq"] = new FileProgram(Reach.Edits, OptionSet.Loose("--arg --argjson --indent -f --from-file -L").WithPairs("--slurpfile --rawfile"), Inputs: "-f --from-file") { Scripts = "-f --from-file" };
        table["uniq"] = new FileProgram(Reach.Filters, OptionSet.Loose("-f --skip-fields -s --skip-chars -w --check-chars"));
        table["sort"] = new FileProgram(Reach.Reads, OptionSet.Loose("-k -t -T -S --files0-from -o --output"), Outputs: "-o --output");
        table["cp"] = new FileProgram(Reach.CopiesTo, OptionSet.Loose(Copy), "-t --target-directory", Recursive: "-r -R -a --recursive --archive");
        table["mv"] = new FileProgram(Reach.MovesTo, OptionSet.Loose(Copy), "-t --target-directory");
        table["ln"] = new FileProgram(Reach.CopiesTo, OptionSet.Loose(Copy), "-t --target-directory");
        table["install"] = new FileProgram(Reach.CopiesTo, OptionSet.Loose("-m --mode -o --owner -g --group " + Copy), "-t --target-directory");
        table["rsync"] = new FileProgram(Reach.CopiesTo, OptionSet.Loose("-e --rsh --exclude --include -f --filter --port --bwlimit --rsync-path --exclude-from --include-from -T --temp-dir --backup-dir"), Recursive: "-r -a --recursive --archive") { Prunes = "--del" };
        table["tee"] = new FileProgram(Reach.Writes, OptionSet.Loose(string.Empty));
        table["touch"] = new FileProgram(Reach.Writes, OptionSet.Loose("-d --date -r --reference -t"));
        table["mkdir"] = new FileProgram(Reach.Writes, OptionSet.Loose("-m --mode"));
        table["truncate"] = new FileProgram(Reach.Writes, OptionSet.Loose("-s --size -r --reference"));
        table["unlink"] = new FileProgram(Reach.Writes, OptionSet.Loose(string.Empty));
        table["shred"] = new FileProgram(Reach.Writes, OptionSet.Loose("-n --iterations -s --size"));
        table["rmdir"] = new FileProgram(Reach.Displaces, OptionSet.Loose(string.Empty));
        table["rm"] = new FileProgram(Reach.Removes, OptionSet.Loose(string.Empty), Recursive: "-r -R --recursive");
        foreach (var name in new[] { "chmod", "chown", "chgrp" }) table[name] = new FileProgram(Reach.ChangesAfterFirst, OptionSet.Loose("--reference"), Recursive: "-R --recursive");
        table["sed"] = new FileProgram(Reach.Edits, OptionSet.Loose("-e --expression -f --file -l --line-length"), Inputs: "-f --file") { Scripts = "-e -f --expression --file", InPlace = SedInPlace };
        table["perl"] = new FileProgram(Reach.Edits, OptionSet.Loose("-e -E -I")) { Scripts = "-e -E", InPlace = SedInPlace };
        table["curl"] = new FileProgram(Reach.Downloads, OptionSet.Loose("-o --output -D --dump-header -c --cookie-jar --output-dir -H --header -d --data -X --request -A --user-agent -u --user -e --referer -x --proxy -m --max-time -w --write-out --url -K --config -b --cookie --netrc-file --cacert --cert --key --url-query --variable --trace --trace-ascii --etag-save --stderr --libcurl --retry --retry-delay --retry-max-time --connect-timeout --max-redirs --connect-to --resolve --unix-socket " + StrictPrograms.CurlBodyOptions), "-o --output -D --dump-header -c --cookie-jar --output-dir --trace --trace-ascii --etag-save --stderr --libcurl", "-T --upload-file -K --config -b --cookie --netrc-file --cacert --cert --key") { CurrentWhen = "-O --remote-name --remote-name-all", CurrentUnless = "--output-dir", AtOptions = "-d --data --data-binary --data-ascii --data-urlencode --json -F --form -H --header --url-query --variable" };
        table["wget"] = new FileProgram(Reach.Downloads, OptionSet.Loose("-O --output-document -P --directory-prefix -o --output-file -a --append-output -i --input-file -U --user-agent --header -e --execute -t --tries -T --timeout --method " + StrictPrograms.WgetBodyOptions), "-O --output-document -P --directory-prefix -o --output-file -a --append-output", "-i --input-file --post-file --body-file") { CurrentUnless = "-O -P --output-document --directory-prefix" };
        table["tar"] = new FileProgram(Reach.Archives, OptionSet.Loose("-f --file -C --directory -T --files-from -X --exclude-from --exclude -I --use-compress-program"));
        table["unzip"] = new FileProgram(Reach.Extracts, OptionSet.Loose("-d -x -P"), "-d");
        table["find"] = new FileProgram(Reach.Finds, OptionSet.Loose(string.Empty));
        table["dd"] = new FileProgram(Reach.Devices, OptionSet.Loose(string.Empty));
        foreach (var name in new[] { "grep", "egrep", "fgrep", "rg", "ag", "ack" })
            table[name] = new FileProgram(Reach.Searches, OptionSet.Loose("-e -f -m -A -B -C --include --exclude --exclude-dir -d -D --label --color --regexp --file --max-count --context --after-context --before-context -g --glob -t -j --type-add --max-depth --iglob"), Inputs: "-f --file", Recursive: "-r -R --recursive") { AlwaysRecursive = name is "rg" or "ag" or "ack" };
        return table;
    }
}
