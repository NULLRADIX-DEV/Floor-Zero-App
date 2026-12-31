namespace FloorZero.Core.Guarding;

internal static class Tar
{
    public static List<ShellWord> Normalize(List<ShellWord> words)
    {
        var args = words.ToList();
        if (args.Count > 0 && !args[0].Text.StartsWith('-') && args[0].Text.All(char.IsAsciiLetter)) args[0] = new ShellWord("-" + args[0].Text);
        return args;
    }

    public static void Collect(ShellCall call, ParsedArgs parsed, PathCollector paths)
    {
        var folder = call.Folder;
        var creates = parsed.Has("-c", "--create", "-r", "-u");
        var extracts = parsed.Has("-x", "--extract", "--get");
        var directories = parsed.ValuesOf("-C", "--directory").ToList();
        foreach (var file in parsed.ValuesOf("-f", "--file")) paths.Add(file, creates ? PathAccess.Write : PathAccess.Read, folder);
        foreach (var file in parsed.ValuesOf("-T", "--files-from", "-X", "--exclude-from")) paths.Add(file, PathAccess.Read, folder);
        foreach (var dir in directories) paths.Add(dir, extracts ? PathAccess.Displace : PathAccess.Read, folder);
        if (extracts && directories.Count == 0 && folder is not null) paths.Add(new ShellWord("."), PathAccess.Displace, folder);
        if (!creates) return;
        var bases = directories.Count == 0 ? [folder] : directories.Select(d => d.Dynamic ? null : ShellPath.Resolve(d.Text, folder).Path).ToList();
        foreach (var word in parsed.Positionals)
        {
            foreach (var root in bases) paths.Add(word, PathAccess.Search, root);
        }
    }
}
