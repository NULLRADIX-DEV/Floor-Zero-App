namespace FloorZero.Core.Guarding;

internal static class SafetyTexts
{
    public static void Collect(ShellCall call, ShellFindings findings)
    {
        findings.Texts.Add(call.Program);
        findings.Texts.AddRange(MessageWords.Without(call).Select(w => w.Text));
        findings.Texts.AddRange(call.Outputs.Concat(call.Inputs).Select(w => w.Text));
        if (call.Arguments.Any(a => a.Dynamic) || call.Arguments.Any(a => Interpreters.IsInline(call.Name, a.Text))) findings.Indirect = true;
    }
}
