namespace FloorZero.Host.Commands;

public static class CommandOptions
{
    // Null for an unknown name, a repeated one or a missing value
    public static IReadOnlyDictionary<string, string>? Parse(IReadOnlyList<string> arguments, params string[] names)
    {
        var values = new Dictionary<string, string>();
        for (var index = 0; index < arguments.Count; index += 2)
        {
            if (!names.Contains(arguments[index]) || index + 1 == arguments.Count || !values.TryAdd(arguments[index], arguments[index + 1]))
            {
                return null;
            }
        }

        return values;
    }
}
