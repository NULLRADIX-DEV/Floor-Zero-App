namespace FloorZero.ClaudeExperiments;

internal static class Recordings
{
    public static int Sanitize(string source, string target, string wordFile)
    {
        var words = PrivateWords(wordFile);
        var lines = RecordingSanitizer.Rewrite(File.ReadLines(source));
        if (Report(source, lines, words)) return 1;
        File.WriteAllLines(target, lines);
        return 0;
    }

    public static int Check(string folder, string wordFile)
    {
        var words = PrivateWords(wordFile);
        var files = Directory.GetFiles(folder, "*.jsonl");
        return files.Length == 0 || files.Count(file => Report(file, File.ReadAllLines(file), words)) > 0 ? 1 : 0;
    }

    private static IReadOnlyList<string> PrivateWords(string file)
    {
        var words = File.ReadLines(file).Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
        return words.Count > 0 ? words : throw new InvalidOperationException($"no private words in {file}");
    }

    private static bool Report(string name, IReadOnlyList<string> lines, IReadOnlyList<string> words)
    {
        var findings = new RecordingCheck(words).Findings(lines);
        foreach (var finding in findings) Console.Error.WriteLine($"{Path.GetFileName(name)}: {finding}");
        return findings.Count > 0;
    }
}
