namespace FloorZero.Engine.Accounts;

internal static class ModelWindow
{
    private static readonly string[] Models = ["opus", "sonnet", "haiku", "fable"];
    private static readonly char[] NameSeparators = ['-', '.', '[', ']'];

    // A model that is not clearly known may use every window
    public static bool AppliesTo(string window, string? model) =>
        ModelOfWindow(window) is not { } own || ModelOfName(model) is not { } name || own == name;

    // Stricter: only a window that surely limits this model
    public static bool SurelyAppliesTo(string window, string? model) =>
        ModelOfWindow(window) is not { } own || model is null || own == ModelOfName(model);

    private static string? ModelOfWindow(string window) =>
        Models.FirstOrDefault(name => window.EndsWith($"_{name}", StringComparison.Ordinal));

    private static string? ModelOfName(string? model)
    {
        var named = model?.ToLowerInvariant().Split(NameSeparators).Intersect(Models).ToList();
        return named is [var only] ? only : null;
    }
}
