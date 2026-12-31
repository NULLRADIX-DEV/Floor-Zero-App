using System.Text;

namespace FloorZero.Tests.Support;

public static class GuardCorpus
{
    public static TheoryData<string, string, string> Rows()
    {
        var data = new TheoryData<string, string, string>();
        foreach (var (tool, rule, text) in Load()) data.Add(tool, rule, text);
        return data;
    }

    public static IEnumerable<(string Tool, string Rule, string Text)> Load() =>
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "corpus", "guard-corpus.tsv"), Encoding.UTF8)
            .Where(line => line.Length > 0)
            .Select(line => line.Split('\t', 3))
            .Select(parts => (parts[0], parts[1], Unescape(parts[2])));

    private static string Unescape(string text)
    {
        var builder = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '\\' || i + 1 == text.Length)
            {
                builder.Append(text[i]);
                continue;
            }

            i++;
            builder.Append(text[i] switch { 'n' => '\n', 't' => '\t', 'r' => '\r', _ => text[i] });
        }

        return builder.ToString();
    }
}
