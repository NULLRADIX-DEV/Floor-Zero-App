using System.Management.Automation.Language;

namespace FloorZero.PowerShell;

internal static class VariableNames
{
    // $x in lower case, $env:X in upper case, null for everything else
    public static string? Of(VariableExpressionAst variable)
    {
        var path = variable.VariablePath;
        var environment = path.IsDriveQualified && path.UserPath.StartsWith("env:", StringComparison.OrdinalIgnoreCase);
        if (path.IsDriveQualified && !environment) return null;
        var name = path.UserPath[(path.UserPath.IndexOf(':') + 1)..];
        if (!IsPlain(name)) return null;
        return environment ? name.ToUpperInvariant() : name.ToLowerInvariant();
    }

    // These change how later commands run or what the guard reads a variable as
    public static bool MaySet(string name) =>
        IsPlain(name)
        && !name.StartsWith("ps", StringComparison.OrdinalIgnoreCase)
        && !name.Equals("pathext", StringComparison.OrdinalIgnoreCase)
        && !name.Equals("executioncontext", StringComparison.OrdinalIgnoreCase)
        && !name.Equals("userprofile", StringComparison.OrdinalIgnoreCase)
        && !name.Equals("pwd", StringComparison.OrdinalIgnoreCase)
        && name != "home"; // $env:HOME goes on to the rules, which deny it

    // The variable an assignment or ++ may change, null for every other target
    public static string? Settable(ExpressionAst target)
    {
        if (target is ConvertExpressionAst typed && WordReader.IsHarmless(typed.Type.TypeName)) target = typed.Child;
        return target is VariableExpressionAst { Splatted: false } variable && Of(variable) is { } name && MaySet(name) ? name : null;
    }

    private static bool IsPlain(string name) =>
        name.Length > 0 && name != "_" && !char.IsAsciiDigit(name[0]) && name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');
}
