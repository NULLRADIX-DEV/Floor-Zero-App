using System.Management.Automation.Language;
using System.Text.RegularExpressions;
using FloorZero.Core.Guarding;
using PsToken = System.Management.Automation.Language.TokenKind;

namespace FloorZero.PowerShell;

internal sealed partial class CommandReader
{
    private readonly ReadingNotes _notes;
    private readonly WordReader _words;
    private readonly PipelineSource _source;
    private readonly CmdletTokens _cmdlets;

    public CommandReader(ReadingNotes notes, WordReader words)
    {
        _notes = notes;
        _words = words;
        _source = new PipelineSource(words);
        _cmdlets = new CmdletTokens(notes, words, _source);
    }

    public List<ShellToken> Read(CommandAst command)
    {
        if (command.CommandElements.Any(element => element.Extent.Text == "--%")) return Refuse(command, "Hinter --% liest PowerShell nichts mehr");
        if (command.InvocationOperator == PsToken.Dot) return Refuse(command, "Eine Datei wird mit . in die Sitzung geladen");
        if (command.CommandElements[0] is not StringConstantExpressionAst { Value: var typed })
            return Refuse(command, "Der Programmname steht in einer Variablen oder einem Block");

        var name = CommandAliases.FullName(typed);
        if (name is "curl" or "wget" or "sc") return Unclear(command, $"{name} bedeutet je nach PowerShell-Version etwas anderes, schreibe {name}.exe oder den Namen des Cmdlets");
        if (name is "cd.." or "cd\\" or "cd~" || Drive().IsMatch(name)) return Unclear(command, $"{name} ist nicht lesbar, schreibe Set-Location mit einem Pfad");
        var arguments = command.CommandElements.Skip(1).ToList();
        return CmdletTable.Find(name) is { } cmdlet ? Cmdlet(command, cmdlet, arguments) : Program(command, typed, name, arguments);
    }

    private List<ShellToken> Cmdlet(CommandAst command, Cmdlet cmdlet, List<CommandElementAst> arguments)
    {
        var binding = CmdletBinding.Of(cmdlet, arguments);
        if (binding.Error is { } error) return Unclear(command, error);
        if (cmdlet.Unix == "cd")
        {
            if (_words.Depth > 0) return Unclear(command, "Set-Location steht nur auf der obersten Ebene, nicht in Klammern oder Blöcken");
            if (binding.Of("Path").Any(path => path is StringConstantExpressionAst { Value: "-" or "+" }))
                return Unclear(command, "Set-Location braucht einen ausgeschriebenen Pfad");
        }

        if (cmdlet.Has(Trait.RunsMembers) && !RunsOnlyBlocks(binding)) return Refuse(command, "ForEach-Object ruft eine Eigenschaft oder Methode beim Namen auf");
        if (cmdlet.Has(Trait.PicksProperties) && binding.Of("Property").Concat(binding.Of("ExpandProperty")).Any(LeadsUp))
            return Refuse(command, "Eine Eigenschaft führt aus dem genannten Ordner hinaus");
        if (binding.Values.Any(pair => pair.Key.Name.EndsWith("Variable", StringComparison.Ordinal) && !pair.Value.All(MaySet)))
            return Refuse(command, ReadingNotes.SetsVariable);

        if (!cmdlet.Has(Trait.Reads)) _notes.Kinds.Add(cmdlet.Name);
        return _cmdlets.Of(command, cmdlet, binding);
    }

    private List<ShellToken> Program(CommandAst command, string typed, string name, List<CommandElementAst> arguments)
    {
        List<ShellToken> piped = CommandKind.IsCmdlet(name) ? _source.Known((PipelineAst)command.Parent, command) : [];
        _source.Forget();
        var onlyVersion = Interpreters.IsInterpreter(ProgramName.Of(name)) && arguments is [{ Extent.Text: "--version" }];
        if (!onlyVersion && AskedEachTime.Reason(name) is { } reason) return Refuse(command, reason);
        if (!ProgramPath().IsMatch(typed)) return Refuse(command, $"Der Name {typed} ist nicht lesbar");
        if (CommandKind.IsCmdlet(name) && SetsVariable(arguments)) return Refuse(command, ReadingNotes.SetsVariable);

        List<ShellToken> result = [Tokens.Word(typed), .. arguments.SelectMany(Argument)];
        var rest = result.Skip(1).ToList();
        // PowerShell takes other dashes too, the program may or may not
        if (rest.Any(word => word.Text is ['\u2013' or '\u2014' or '\u2015', ..])) return Unclear(command, "Schreibe Optionen mit -");
        if (CommandKind.IsCmdlet(name) && !CmdletTable.TakesText(name) && rest.Any(word => CmdletPath.IsProviderArgument(word.Text)))
            return Refuse(command, "Der Pfad gehört nicht zum Dateisystem");
        if (rest.Any(word => word.Text.Length == 0 || word.Text.Contains('"') || word.Text.Contains(' ') && word.Text.EndsWith('\\')))
            return Unclear(command, "Anführungszeichen, leere Texte und Pfade mit Leerzeichen und \\ am Ende kommen bei Programmen verändert an, benutze das Bash-Werkzeug");

        var shellWords = rest.Select(word => word.ToWord()).ToList();
        // Not refused, so the rules still see what is started
        if (StartedProgram.Why(ProgramName.Of(name), shellWords) is { } why)
        {
            _notes.NoKind.Add(why);
            return [.. result, .. piped];
        }

        if (typed.IndexOfAny(['/', '\\']) >= 0)
        {
            // Such a name would be stripped and the file itself never checked
            return PrefixPrograms.Find(ProgramName.Of(typed), shellWords) is null
                ? result
                : Refuse(command, $"{typed} heißt wie ein Hilfsprogramm, das andere Befehle startet");
        }

        if (CommandKind.Of(name, shellWords) is not { } kind)
        {
            // The rules still see the command, it only never stands
            _notes.NoKind.Add($"Claude möchte {name} benutzen.\nDer Wächter erkennt nicht, was dabei passieren soll.");
            return [.. result, .. piped];
        }

        // A variable could turn into any option of git
        var reads = !rest.Any(word => word.Dynamic) && ReadingCommands.Passes(kind, [.. rest.Select(word => word.Text)]);
        if (!reads) _notes.Kinds.Add(kind);
        return [.. result, .. piped];
    }

    private static bool RunsOnlyBlocks(CmdletBinding binding) =>
        binding.Values.Where(pair => pair.Key.Name is "Process" or "Begin" or "End" or "RemainingScripts")
            .SelectMany(pair => pair.Value)
            .SelectMany(value => value is ArrayLiteralAst list ? list.Elements : [value])
            .All(value => value is ScriptBlockExpressionAst);

    private static bool LeadsUp(ExpressionAst value) =>
        value is ArrayLiteralAst list ? list.Elements.Any(LeadsUp) : value is StringConstantExpressionAst { Value: var name } && WordReader.LeadsUp(name);

    private static bool MaySet(ExpressionAst value) =>
        value is StringConstantExpressionAst { Value: var name } && VariableNames.MaySet(name.TrimStart('+'));

    private static bool SetsVariable(List<CommandElementAst> arguments) =>
        arguments.Index().Any(pair => pair.Item is CommandParameterAst option
                                      && CmdletTable.MayNameVariable(option.ParameterName)
                                      && (option.Argument ?? arguments.ElementAtOrDefault(pair.Index + 1) as ExpressionAst) is { } value
                                      && !MaySet(value));

    private List<ShellToken> Argument(CommandElementAst argument)
    {
        if (argument is ExpressionAst expression) return _words.Read(expression);
        var option = (CommandParameterAst)argument;
        if (option.Argument is null) return [Tokens.Word(option.Extent.Text)];
        var value = _words.One(option.Argument);
        return [value with { Text = $"-{option.ParameterName}:{value.Text}" }];
    }

    private List<ShellToken> Refuse(CommandAst command, string reason)
    {
        _words.Refuse(reason);
        return ArgumentsOnly(command);
    }

    private List<ShellToken> Unclear(CommandAst command, string hint)
    {
        _notes.Unclear.Add(hint);
        return ArgumentsOnly(command);
    }

    // The commands inside the arguments still run, so the rules see them
    private List<ShellToken> ArgumentsOnly(CommandAst command)
    {
        _source.Forget();
        var arguments = command.CommandElements.Where((element, i) => i > 0 || element is not StringConstantExpressionAst).SelectMany(Argument).ToList();
        return [Tokens.Word("echo"), Tokens.ComputedFrom(arguments)];
    }

    [GeneratedRegex(@"^(?:[A-Za-z]:[\\/])?[\w.\-+ ()~\\/]+$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex ProgramPath();

    [GeneratedRegex(@"^[a-z]:$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Drive();
}
