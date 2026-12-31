namespace FloorZero.Core.Guarding;

internal static class OptionReader
{
    public static ParsedArgs Read(IReadOnlyList<ShellWord> args, OptionSet set, bool leadingOnly = false)
    {
        var result = new ParsedArgs();
        for (var i = 0; i < args.Count; i++)
        {
            var word = args[i];
            var text = word.Text;
            if (text == "--")
            {
                result.Rest.AddRange(args.Skip(i + 1));
                result.Positionals.AddRange(args.Skip(i + 1));
                break;
            }

            if (word.Dynamic && !LiteralOption(text) || text.Length < 2 || text[0] != '-')
            {
                result.Positionals.Add(word);
                if (leadingOnly)
                {
                    result.Rest.AddRange(args.Skip(i));
                    break;
                }

                continue;
            }

            if (text.StartsWith("--", StringComparison.Ordinal)) ReadLong(args, ref i, set, result);
            else ReadShort(args, ref i, set, result);
        }

        return result;
    }

    private static bool LiteralOption(string text)
    {
        if (text.Length < 2 || text[0] != '-' || text[1] is '$' or '`' or '-' && text.Length < 3) return false;
        var end = text.StartsWith("--", StringComparison.Ordinal) && text.IndexOf('=') is var eq and >= 0 ? eq : text.StartsWith("--", StringComparison.Ordinal) ? text.Length : 2;
        return text.AsSpan(0, end).IndexOfAny(['$', '`', '*', '?']) < 0;
    }

    private static void ReadLong(IReadOnlyList<ShellWord> args, ref int i, OptionSet set, ParsedArgs result)
    {
        var text = args[i].Text;
        var equals = text.IndexOf('=');
        var name = equals < 0 ? text : text[..equals];
        Check(name, set, result);
        if (equals >= 0) result.Options.Add(new ParsedOption(name, new ShellWord(text[(equals + 1)..], args[i].Dynamic, args[i].Glob)));
        else if (set.Values.Contains(name))
        {
            var value = i + 1 < args.Count ? args[++i] : null;
            var extra = set.Pairs.Contains(name) && i + 1 < args.Count ? args[++i] : null;
            result.Options.Add(new ParsedOption(name, value, extra));
        }
        else result.Options.Add(new ParsedOption(name, null));
    }

    private static void ReadShort(IReadOnlyList<ShellWord> args, ref int i, OptionSet set, ParsedArgs result)
    {
        var text = args[i].Text;
        for (var j = 1; j < text.Length; j++)
        {
            var name = "-" + text[j];
            Check(name, set, result);
            if (!set.Values.Contains(name))
            {
                result.Options.Add(new ParsedOption(name, null));
                continue;
            }

            var attached = text[(j + 1)..];
            var value = attached.Length > 0 ? new ShellWord(attached, args[i].Dynamic, args[i].Glob) : i + 1 < args.Count ? args[++i] : null;
            result.Options.Add(new ParsedOption(name, value));
            return;
        }

        if (args[i].Dynamic) result.Positionals.Add(args[i]);
    }

    private static void Check(string name, OptionSet set, ParsedArgs result)
    {
        if (set.Known is not null && !set.Known.Contains(name)) result.Unknown.Add(name);
    }
}
