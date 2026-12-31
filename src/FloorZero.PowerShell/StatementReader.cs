using System.Management.Automation.Language;
using FloorZero.Core.Guarding;
using PsToken = System.Management.Automation.Language.TokenKind;

namespace FloorZero.PowerShell;

internal sealed class StatementReader(ReadingNotes notes)
{
    public static bool IsPlain(ScriptBlockAst script) =>
        script is { ParamBlock: null, BeginBlock: null, ProcessBlock: null, DynamicParamBlock: null, CleanBlock: null };

    public List<ShellToken> Read(ScriptBlockAst script, int depth) => Read(All(script.EndBlock.Statements, script.EndBlock.Traps), depth);

    public List<ShellToken> Read(IEnumerable<StatementAst> statements, int depth)
    {
        List<ShellToken> tokens = [];
        if (depth > ShellLimits.MaxDepth)
        {
            notes.Unclear.Add("Zu tief verschachtelt");
            return tokens;
        }

        foreach (var statement in statements)
        {
            Statement(statement, tokens, depth);
            tokens.Add(Tokens.Next);
        }

        return tokens;
    }

    public static IEnumerable<StatementAst> All(IEnumerable<StatementAst> statements, IEnumerable<TrapStatementAst>? traps) =>
        statements.Concat(traps ?? []);

    private static IEnumerable<StatementAst> All(StatementBlockAst? block) => block is null ? [] : All(block.Statements, block.Traps);

    private void Statement(StatementAst statement, List<ShellToken> tokens, int depth)
    {
        switch (statement)
        {
            case PipelineAst pipeline: Pipeline(pipeline, tokens, depth); break;
            case CommandExpressionAst expression: Element(expression, tokens, depth); break;
            case PipelineChainAst chain: Chain(chain, tokens, depth); break;
            case AssignmentStatementAst assignment: Assign(assignment, tokens, depth); break;
            case IfStatementAst branch:
                Block(tokens, depth, [.. branch.Clauses.SelectMany(c => All(c.Item2).Prepend(c.Item1)), .. All(branch.ElseClause)]);
                break;
            case ForEachStatementAst loop: ForEach(loop, tokens, depth); break;
            case ForStatementAst loop: Block(tokens, depth, [.. Present(loop.Initializer, loop.Condition, loop.Iterator), .. All(loop.Body)]); break;
            case LoopStatementAst loop: Block(tokens, depth, [.. Present(loop.Condition), .. All(loop.Body)]); break;
            case TryStatementAst attempt:
                Block(tokens, depth, [.. All(attempt.Body), .. attempt.CatchClauses.SelectMany(c => All(c.Body)), .. All(attempt.Finally)]);
                break;
            case ReturnStatementAst value: Block(tokens, depth, Present(value.Pipeline)); break;
            case ExitStatementAst value: Block(tokens, depth, Present(value.Pipeline)); break;
            case ThrowStatementAst value: Block(tokens, depth, Present(value.Pipeline)); break;
            case BreakStatementAst or ContinueStatementAst: break;
            case TrapStatementAst trap:
                Unread();
                Block(tokens, depth, [.. All(trap.Body)]);
                break;
            case SwitchStatementAst choice: Switch(choice, tokens, depth); break;
            case FunctionDefinitionAst function:
                Unread();
                tokens.AddRange([Tokens.Word("echo"), Inside(function.Body, function.Parameters, depth)]);
                break;
            default: Unread(); break;
        }
    }

    private void Switch(SwitchStatementAst choice, List<ShellToken> tokens, int depth)
    {
        Unread();
        var words = new WordReader(notes, this, depth);
        tokens.AddRange([Tokens.Word("echo"), Tokens.ComputedFrom(Tokens.OnlyCommands([.. choice.Clauses.SelectMany(clause => words.Read(clause.Item1))])), Tokens.Next]);
        Block(tokens, depth, [choice.Condition, .. choice.Clauses.SelectMany(clause => All(clause.Item2)), .. All(choice.Default)]);
    }

    // What runs when a block with its own parameters or parts is called
    public ShellToken Inside(ScriptBlockAst script, IEnumerable<ParameterAst>? parameters, int depth)
    {
        var words = new WordReader(notes, this, depth);
        var defaults = (parameters ?? script.ParamBlock?.Parameters.AsEnumerable() ?? [])
            .Select(parameter => parameter.DefaultValue).OfType<ExpressionAst>().SelectMany(words.Read).ToList();
        var parts = new[] { script.DynamicParamBlock, script.BeginBlock, script.ProcessBlock, script.EndBlock, script.CleanBlock }.OfType<NamedBlockAst>();
        var body = Read(parts.SelectMany(part => All(part.Statements, part.Traps)), depth + 1);
        return Tokens.Computed([.. Tokens.ComputedFrom(defaults).Substitutions ?? [], body]);
    }

    private static IEnumerable<StatementAst> Present(params StatementAst?[] statements) => statements.OfType<StatementAst>();

    private void Unread() => notes.EachTime.Add("Funktionen, Klassen und seltene Anweisungen werden nicht gelesen");

    private void Block(List<ShellToken> tokens, int depth, IEnumerable<StatementAst> inner)
    {
        var statements = inner.ToList();
        if (statements.Count > 0) tokens.AddRange([Tokens.Word("echo"), Tokens.Computed(Read(statements, depth + 1))]);
    }

    private void Chain(PipelineChainAst chain, List<ShellToken> tokens, int depth)
    {
        if (chain.Background) Background();
        List<(string Operator, PipelineAst Part)> parts = [];
        ChainableAst current = chain;
        while (current is PipelineChainAst next)
        {
            parts.Add((next.Operator == PsToken.AndAnd ? "&&" : "||", (PipelineAst)next.RhsPipeline));
            current = next.LhsPipelineChain;
        }

        Statement((StatementAst)current, tokens, depth);
        for (var i = parts.Count - 1; i >= 0; i--)
        {
            tokens.Add(Tokens.Separator(parts[i].Operator));
            Statement(parts[i].Part, tokens, depth);
        }
    }

    private void Background() => notes.EachTime.Add("Befehle mit & im Hintergrund werden nicht gelesen");

    private void Pipeline(PipelineAst pipeline, List<ShellToken> tokens, int depth)
    {
        if (pipeline.Background) Background();
        var commands = new CommandReader(notes, new WordReader(notes, this, depth));
        for (var i = 0; i < pipeline.PipelineElements.Count; i++)
        {
            if (i > 0) tokens.Add(Tokens.Pipe);
            if (pipeline.PipelineElements[i] is CommandAst command)
            {
                tokens.AddRange(commands.Read(command));
                Redirections(command, tokens, depth);
            }
            else Element(pipeline.PipelineElements[i], tokens, depth);
        }
    }

    private void Element(CommandBaseAst element, List<ShellToken> tokens, int depth)
    {
        if (element is CommandExpressionAst expression) tokens.AddRange([Tokens.Word("echo"), .. new WordReader(notes, this, depth).Read(expression.Expression)]);
        Redirections(element, tokens, depth);
    }

    private void Redirections(CommandBaseAst element, List<ShellToken> tokens, int depth)
    {
        foreach (var redirection in element.Redirections.OfType<FileRedirectionAst>())
        {
            if (redirection.Location is VariableExpressionAst { VariablePath.UserPath: var name } && name.Equals("null", StringComparison.OrdinalIgnoreCase)) continue;
            notes.Kinds.Add("out-file");
            var words = new WordReader(notes, this, depth);
            tokens.AddRange([Tokens.Output, CmdletPath.Of(words.One(redirection.Location), words)]);
        }
    }

    private void Assign(AssignmentStatementAst assignment, List<ShellToken> tokens, int depth)
    {
        var words = new WordReader(notes, this, depth);
        if (VariableNames.Settable(assignment.Left) is not { } name)
        {
            words.Refuse(ReadingNotes.SetsVariable);
            tokens.AddRange([Tokens.Word("echo"), Tokens.ComputedFrom(words.Read(assignment.Left)), Tokens.Next]);
            Block(tokens, depth, [assignment.Right]);
            return;
        }

        List<ShellToken> values = assignment.Right is CommandExpressionAst { Redirections.Count: 0 } simple
            ? words.Read(simple.Expression)
            : [Tokens.Computed(Read([assignment.Right], depth + 1))];
        Set(name, values.Count == 0 ? [Tokens.Word(string.Empty)] : values, tokens);
    }

    private void ForEach(ForEachStatementAst loop, List<ShellToken> tokens, int depth)
    {
        if (VariableNames.Of(loop.Variable) is { } name && VariableNames.MaySet(name))
        {
            var values = loop.Condition is PipelineAst { PipelineElements: [CommandExpressionAst { Expression: var items }] }
                ? new WordReader(notes, this, depth).Read(items)
                : [Tokens.Computed()];
            Set(name, values, tokens);
            tokens.Add(Tokens.Next);
        }
        else notes.EachTime.Add(ReadingNotes.SetsVariable);

        Block(tokens, depth, [loop.Condition, .. All(loop.Body)]);
    }

    private static void Set(string name, IEnumerable<ShellToken> values, List<ShellToken> tokens)
    {
        var assigned = values.Select(value => value with { Text = $"{name}={value.Text}" });
        tokens.AddRange(assigned.SelectMany((value, i) => i == 0 ? [value] : new[] { Tokens.Next, value }));
    }
}
