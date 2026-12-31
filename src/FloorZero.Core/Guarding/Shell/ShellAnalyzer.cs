namespace FloorZero.Core.Guarding;

internal static class ShellAnalyzer
{
    internal static void Run(string text, string? folder, bool remote, int depth, ShellFindings findings)
    {
        if (text.Length > ShellLimits.MaxText)
        {
            findings.Unclear.Add("Der Befehl ist zu lang, teile ihn auf");
            findings.Texts.Add(text[..ShellLimits.MaxText]);
            return;
        }

        if (text.Any(c => char.IsControl(c) && c is not ('\t' or '\n')))
        {
            findings.Unclear.Add("Der Befehl enthält Steuerzeichen");
            findings.Texts.Add(text);
            return;
        }

        IReadOnlyList<ShellToken> tokens;
        try
        {
            tokens = ShellScanner.Scan(text);
        }
        catch (UnclearException e)
        {
            findings.Unclear.Add(e.Message);
            findings.Texts.Add(text);
            return;
        }

        var parser = new ShellParser(findings, new ShellExpander(findings));
        parser.Parse(tokens, new ShellState { Folders = [folder], Remote = remote }, depth);
    }
}
