using System.Management.Automation.Language;
using FloorZero.Core.Guarding;
using PsToken = System.Management.Automation.Language.TokenKind;

namespace FloorZero.PowerShell;

internal sealed class WordReader(ReadingNotes notes, StatementReader statements, int depth)
{
    private static readonly HashSet<string> Methods = new(
        ["Trim", "TrimStart", "TrimEnd", "Split", "ToString", "StartsWith", "EndsWith", "Contains", "IndexOf", "Substring",
            "ToLower", "ToUpper", "ToLowerInvariant", "ToUpperInvariant", "PadLeft", "PadRight", "AddDays", "AddHours", "AddMinutes"],
        StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> Types = new(
        ["math", "string", "int", "long", "double", "decimal", "bool", "char", "datetime", "timespan", "guid", "version", "regex", "convert",
            "array", "object", "pscustomobject", "ordered", "switch", "void", "io.path", "string[]", "int[]", "object[]"],
        StringComparer.OrdinalIgnoreCase);

    // Their arguments say what to look for in a text
    private static readonly HashSet<string> Searching = new(
        ["Trim", "TrimStart", "TrimEnd", "Split", "StartsWith", "EndsWith", "Contains", "IndexOf"], StringComparer.OrdinalIgnoreCase);

    // One creates a file, the others name a folder that is nowhere in the text
    private static readonly HashSet<string> Refused = new(["GetTempFileName", "GetDirectoryName", "GetPathRoot"], StringComparer.OrdinalIgnoreCase);

    private static readonly PsToken[] Comparisons =
    [
        PsToken.Ieq, PsToken.Ine, PsToken.Igt, PsToken.Ige, PsToken.Ilt, PsToken.Ile, PsToken.Ilike, PsToken.Inotlike,
        PsToken.Imatch, PsToken.Inotmatch, PsToken.Icontains, PsToken.Inotcontains, PsToken.Iin, PsToken.Inotin,
        PsToken.Ceq, PsToken.Cne, PsToken.Cgt, PsToken.Cge, PsToken.Clt, PsToken.Cle, PsToken.Clike, PsToken.Cnotlike,
        PsToken.Cmatch, PsToken.Cnotmatch, PsToken.Ccontains, PsToken.Cnotcontains, PsToken.Cin, PsToken.Cnotin,
        PsToken.Is, PsToken.IsNot,
    ];

    private static readonly PsToken[] Joining = [PsToken.Plus, PsToken.Join, PsToken.Isplit, PsToken.Csplit, PsToken.Ireplace, PsToken.Creplace];

    private static readonly PsToken[] Steps = [PsToken.PlusPlus, PsToken.MinusMinus, PsToken.PostfixPlusPlus, PsToken.PostfixMinusMinus];

    private static readonly HashSet<string> Upward = new(["Parent", "Root", "PSParentPath"], StringComparer.OrdinalIgnoreCase);

    public int Depth => depth;

    // A folder above a listed one is nowhere in the text
    public static bool LeadsUp(string member) => Upward.Contains(member);

    public static bool IsHarmless(ITypeName type) => Types.Contains(Short(type));

    private static string Short(ITypeName type) =>
        type.FullName.StartsWith("System.", StringComparison.OrdinalIgnoreCase) ? type.FullName["System.".Length..] : type.FullName;

    public ShellToken One(ExpressionAst expression)
    {
        var words = Read(expression);
        if (words.Count == 1) return words[0];
        notes.Unclear.Add("Hier steht genau ein Wert");
        return Tokens.ComputedFrom(words);
    }

    public ShellToken Refuse(string reason)
    {
        notes.EachTime.Add(reason);
        return Tokens.Computed();
    }

    public List<ShellToken> Read(ExpressionAst expression)
    {
        switch (expression)
        {
            case ExpandableStringExpressionAst text: return [Expand(text)];
            case StringConstantExpressionAst text: return [Checked(text.Value)];
            case ConstantExpressionAst number: return [Tokens.Word(number.Extent.Text)];
            case VariableExpressionAst { Splatted: true }: return [Refuse("Splatting mit @ wird nicht gelesen")];
            case VariableExpressionAst variable: return Variable(variable);
            case ArrayLiteralAst list: return [.. list.Elements.SelectMany(Read)];
            case ArrayExpressionAst array: return Inner(StatementReader.All(array.SubExpression.Statements, array.SubExpression.Traps));
            case SubExpressionAst sub: return Inner(StatementReader.All(sub.SubExpression.Statements, sub.SubExpression.Traps));
            case ParenExpressionAst paren: return Inner([paren.Pipeline]);
            case ScriptBlockExpressionAst block when StatementReader.IsPlain(block.ScriptBlock):
                return [Tokens.Computed(statements.Read(block.ScriptBlock, depth + 1))];
            case ScriptBlockExpressionAst block:
                Refuse("Ein Block mit Parametern oder Teilen wird nicht gelesen");
                return [statements.Inside(block.ScriptBlock, null, depth)];
            case HashtableAst table: return [Table(table)];
            case ConvertExpressionAst convert when IsHarmless(convert.Type.TypeName): return Read(convert.Child);
            case TypeExpressionAst type when IsHarmless(type.TypeName): return [Tokens.Computed()];
            case InvokeMemberExpressionAst call:
                if (!IsHarmless(call)) Refuse("Der Befehl ruft Funktionen direkt auf, die der Wächter nicht prüfen kann");
                return [Call(call)];
            case MemberExpressionAst { Member: StringConstantExpressionAst { Value: var name } } member when LeadsUp(name):
                Refuse($"{name} führt aus dem genannten Ordner hinaus");
                return [Combine([member.Expression])];
            case MemberExpressionAst { Static: true, Member: StringConstantExpressionAst } member when IsHarmlessOwner(member.Expression):
                return [Tokens.Computed()];
            case MemberExpressionAst { Static: false, Member: StringConstantExpressionAst } member:
                return [MemberOf(member.Expression)];
            case UnaryExpressionAst step when Steps.Contains(step.TokenKind) && VariableNames.Settable(step.Child) is null:
                Refuse(ReadingNotes.SetsVariable);
                return [Combine([step.Child])];
            case IndexExpressionAst index: return [Combine([index.Target, index.Index])];
            case BinaryExpressionAst binary: return [Binary(binary)];
            case UnaryExpressionAst unary: return [Combine([unary.Child])];
            case TernaryExpressionAst choice: return [.. Read(choice.Condition), .. Read(choice.IfTrue), .. Read(choice.IfFalse)];
            default:
                var word = Refuse("Ein Teil des Befehls ist für den Wächter nicht lesbar");
                return expression switch
                {
                    ConvertExpressionAst unknown => [Combine([unknown.Child])],
                    MemberExpressionAst unknown => [Combine([unknown.Expression, (ExpressionAst)unknown.Member])],
                    _ => [word],
                };
        }
    }

    private static bool IsHarmlessOwner(ExpressionAst owner) =>
        owner is TypeExpressionAst type && (IsHarmless(type.TypeName) || Short(type.TypeName).Equals("environment", StringComparison.OrdinalIgnoreCase));

    private static bool IsHarmless(InvokeMemberExpressionAst call)
    {
        if (call.Member is not StringConstantExpressionAst { Value: var method }) return false;
        if (call.Static) return call.Expression is TypeExpressionAst owner && IsHarmless(owner.TypeName) && !Refused.Contains(method);
        // Replace of a file object writes, so only texts may use it
        return Methods.Contains(method) || method.Equals("Replace", StringComparison.OrdinalIgnoreCase) && call.Expression is StringConstantExpressionAst;
    }

    private ShellToken Combine(IEnumerable<ExpressionAst> parts) => Tokens.ComputedFrom(parts.SelectMany(Read).ToList());

    private ShellToken Call(InvokeMemberExpressionAst call)
    {
        var name = (call.Member as StringConstantExpressionAst)?.Value;
        List<ShellToken> target = [.. Read(call.Expression), .. name is null ? Read((ExpressionAst)call.Member) : []];
        IEnumerable<ShellToken> arguments = (call.Arguments ?? Enumerable.Empty<ExpressionAst>()).SelectMany(Read).ToList();
        if (name is not null && Searching.Contains(name)) arguments = Tokens.OnlyCommands(arguments);
        else if (Joins(call, name)) arguments = Tokens.WithoutSeparators(arguments);
        return Tokens.ComputedFrom([.. target, .. arguments]);
    }

    // [IO.Path]::Join is not meant, there a leading separator is the root
    private static bool Joins(InvokeMemberExpressionAst call, string? name) =>
        string.Equals(name, "Replace", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Join", StringComparison.OrdinalIgnoreCase)
        && call.Expression is TypeExpressionAst type && Short(type.TypeName).Equals("string", StringComparison.OrdinalIgnoreCase);

    // $f.FullName stays the variable $f, so the rules use the values it may hold
    private ShellToken MemberOf(ExpressionAst owner)
    {
        var words = Read(owner);
        return owner is VariableExpressionAst && words is [{ Dynamic: true, Substitutions: null } variable] ? variable : Tokens.ComputedFrom(words);
    }

    private ShellToken Table(HashtableAst table)
    {
        var keys = Combine(table.KeyValuePairs.Select(pair => pair.Item1));
        var values = statements.Read(table.KeyValuePairs.Select(pair => pair.Item2), depth + 1);
        return Tokens.Computed([.. keys.Substitutions ?? [], values]);
    }

    private ShellToken Binary(BinaryExpressionAst binary)
    {
        var left = Read(binary.Left);
        var right = Read(binary.Right);
        if (binary.Operator == PsToken.Plus && left is [{ Dynamic: false } first] && right is [{ Dynamic: false } second])
            return Tokens.Word(first.Text + second.Text);
        IEnumerable<ShellToken> kept = right;
        if (Comparisons.Contains(binary.Operator)) kept = Tokens.OnlyCommands(right);
        else if (Joining.Contains(binary.Operator)) kept = Tokens.WithoutSeparators(right);
        return Tokens.ComputedFrom([.. left, .. kept]);
    }

    private List<ShellToken> Inner(IEnumerable<StatementAst> body)
    {
        var inner = body.ToList();
        return inner is [PipelineAst { Background: false, PipelineElements: [CommandExpressionAst { Redirections.Count: 0 } only] }]
            ? Read(only.Expression)
            : [Tokens.Computed(statements.Read(inner, depth + 1))];
    }

    private List<ShellToken> Variable(VariableExpressionAst variable)
    {
        if (VariableNames.Of(variable) is not { } name)
            return variable.VariablePath.UserPath is "_" or "?" or "$" or "^" ? [Tokens.Word("$_", true)] : [Refuse($"Die Variable {variable.Extent.Text} wird nicht gelesen")];
        if (name == "null") return [];
        // Only these hold in PowerShell what they hold for the guard
        var known = name switch
        {
            "home" or "USERPROFILE" => ShellVariables.Home(),
            "TEMP" or "TMP" => ShellVariables.Value(name),
            _ => null,
        };
        return [known is not null ? Tokens.Word(known) : Tokens.Word(name == "pwd" ? "$PWD" : "$" + name, true)];
    }

    private ShellToken Expand(ExpandableStringExpressionAst text)
    {
        // An escaped $ looks like the place of a variable
        if (text.Extent.Text.Contains("`$", StringComparison.Ordinal) || text.NestedExpressions.Any(part => part.Extent.Text.Contains('`')))
            return Unreadable();

        var value = text.Value;
        var dynamic = false;
        var at = 0;
        List<IReadOnlyList<ShellToken>> inner = [];
        foreach (var part in text.NestedExpressions)
        {
            var words = Read(part);
            var word = words.Count == 1 ? words[0] : Tokens.ComputedFrom(words);
            at = value.IndexOf(part.Extent.Text, at, StringComparison.Ordinal);
            if (at < 0) return Unreadable();
            value = value[..at] + word.Text + value[(at + part.Extent.Text.Length)..];
            at += word.Text.Length;
            dynamic |= word.Dynamic;
            inner.AddRange(word.Substitutions ?? []);
        }

        return Checked(value) with { Dynamic = dynamic, Substitutions = inner.Count == 0 ? null : inner };
    }

    private ShellToken Unreadable()
    {
        notes.Unclear.Add("Ein Text mit ` und Variablen ist nicht lesbar, schreibe ihn in einfachen Anführungszeichen");
        return Tokens.Computed();
    }

    private ShellToken Checked(string text)
    {
        if (text.Any(c => char.IsControl(c) && c is not ('\t' or '\n' or '\r'))) notes.Unclear.Add("Der Befehl enthält Steuerzeichen");
        return Tokens.Word(text);
    }
}
