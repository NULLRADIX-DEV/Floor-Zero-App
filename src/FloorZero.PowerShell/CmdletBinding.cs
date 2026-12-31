using System.Management.Automation.Language;

namespace FloorZero.PowerShell;

internal sealed record CmdletBinding(IReadOnlyDictionary<CmdletParameter, List<ExpressionAst>> Values, string? Error)
{
    public bool Has(string name) => Values.Keys.Any(parameter => parameter.Name == name);

    public IReadOnlyList<ExpressionAst> Of(string name) => Values.FirstOrDefault(pair => pair.Key.Name == name).Value ?? [];

    // Named parameters first, then the other values fill the free positions
    public static CmdletBinding Of(Cmdlet cmdlet, IReadOnlyList<CommandElementAst> arguments)
    {
        Dictionary<CmdletParameter, List<ExpressionAst>> values = [];
        List<ExpressionAst> positional = [];
        for (var i = 0; i < arguments.Count; i++)
        {
            if (arguments[i] is not CommandParameterAst named)
            {
                positional.Add((ExpressionAst)arguments[i]);
                continue;
            }

            if (cmdlet.Find(named.ParameterName) is not { } parameter)
                return Failed($"Der Parameter -{named.ParameterName} von {cmdlet.Name} ist nicht bekannt, schreibe ihn ganz aus");
            var value = named.Argument;
            if (value is null && parameter.Role != Role.Switch)
            {
                value = ++i < arguments.Count ? arguments[i] as ExpressionAst : null;
                if (value is null) return Failed($"Hinter -{named.ParameterName} fehlt der Wert");
            }

            Add(values, parameter, value);
        }

        var literal = values.Keys.Any(parameter => parameter.Is("LiteralPath"));
        foreach (var value in positional)
        {
            var parameter = cmdlet.Parameters
                .Where(p => p.Position is not null && !values.ContainsKey(p) && !(literal && (p.Name == "Path" || p.Name == "FilePath")))
                .MinBy(p => p.Position);
            parameter ??= cmdlet.Has(Trait.TakesRest) ? cmdlet.Parameters[0] : null;
            if (parameter is null) return Failed($"{cmdlet.Name} hat zu viele Werte, schreibe die Parameter aus");
            Add(values, parameter, value);
        }

        return new CmdletBinding(values, null);
    }

    private static CmdletBinding Failed(string error) => new(new Dictionary<CmdletParameter, List<ExpressionAst>>(), error);

    private static void Add(Dictionary<CmdletParameter, List<ExpressionAst>> values, CmdletParameter parameter, ExpressionAst? value)
    {
        if (!values.TryGetValue(parameter, out var list)) values[parameter] = list = [];
        if (value is not null) list.Add(value);
    }
}
