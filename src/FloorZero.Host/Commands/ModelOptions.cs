using System.Globalization;

namespace FloorZero.Host.Commands;

// Null means: as the session was started, for a new one the default
public sealed record ModelOptions(string? Model = null, decimal? MaxBudgetUsd = null)
{
    public const string ModelName = "--model";
    public const string BudgetName = "--max-budget-usd";
    public const string DefaultModel = "sonnet";

    // Null for a budget that is no positive number
    public static ModelOptions? From(IReadOnlyDictionary<string, string> values)
    {
        var model = values.GetValueOrDefault(ModelName);
        if (!values.TryGetValue(BudgetName, out var text))
        {
            return new ModelOptions(model);
        }

        return decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var budget) && budget > 0
            ? new ModelOptions(model, budget)
            : null;
    }
}
