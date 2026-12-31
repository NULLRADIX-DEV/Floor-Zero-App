namespace FloorZero.Host.Guarding;

// File is null for a line of the commit message
internal sealed record AddedLine(string Commit, string? File, int Number, string Text);

// Reads the output of git log with %x00%H%n%B%x00 and patches
internal static class PushLog
{
    public static IEnumerable<AddedLine> AddedLines(string log)
    {
        var commit = string.Empty;
        var file = string.Empty;
        var inMessage = false;
        var inHunk = false;
        var number = 0;
        for (var start = 0; start < log.Length;)
        {
            var end = log.IndexOf('\n', start);
            if (end < 0) end = log.Length;
            var line = log[start..end];
            start = end + 1;

            if (inMessage)
            {
                // A message without a last line break ends on the same line as its mark
                var mark = line.IndexOf('\0');
                if (mark < 0) yield return new AddedLine(commit, null, ++number, line);
                else
                {
                    inMessage = false;
                    if (mark > 0) yield return new AddedLine(commit, null, ++number, line[..mark]);
                }
            }
            else if (line.StartsWith('\0'))
            {
                (commit, inMessage, inHunk, number) = (line[1..], true, false, 0);
            }
            else if (line.StartsWith("diff --git ", StringComparison.Ordinal))
            {
                inHunk = false;
            }
            else if (line.StartsWith("@@ ", StringComparison.Ordinal))
            {
                (inHunk, number) = (true, FirstNewLine(line));
            }
            else if (inHunk && line.StartsWith('+'))
            {
                yield return new AddedLine(commit, file, number++, line[1..]);
            }
            else if (!inHunk && line.StartsWith("+++ ", StringComparison.Ordinal))
            {
                file = line[4..].Trim().Trim('"');
                if (file.StartsWith("b/", StringComparison.Ordinal)) file = file[2..];
            }
        }
    }

    // @@ -1,2 +3,4 @@
    private static int FirstNewLine(string header)
    {
        var from = header.IndexOf('+') + 1;
        var length = header.AsSpan(from).IndexOfAny(',', ' ');
        return int.Parse(header.AsSpan(from, length), System.Globalization.CultureInfo.InvariantCulture);
    }
}
