using System.Management.Automation.Language;
using FloorZero.Core.Guarding;

namespace FloorZero.PowerShell;

// The paths a later command of a pipeline gets from the commands before it
internal sealed class PipelineSource(WordReader words)
{
    private List<ShellToken>? _listed;

    public static ShellToken Below(ShellToken path) => path with { Text = path.Text.TrimEnd('\\', '/') + "/*" };

    public void Forget() => _listed = null;

    public void Note(Cmdlet cmdlet, CmdletBinding binding, List<ShellToken> paths)
    {
        if (cmdlet.Has(Trait.Lists) && !binding.Has("Name"))
            _listed = paths.Count == 0 ? [Tokens.Word(".")] : [.. paths];
        else if (!cmdlet.Has(Trait.PassesOn) || cmdlet.Has(Trait.PicksProperties) && (binding.Has("Property") || binding.Has("ExpandProperty")))
            _listed = null;
    }

    public List<ShellToken> For(PipelineAst pipeline, CommandAst command) =>
        Known(pipeline, command) is { Count: > 0 } known ? known : [Tokens.Word("$_", true)];

    // Empty for the first command and after a command that says nothing about paths
    public List<ShellToken> Known(PipelineAst pipeline, CommandAst command)
    {
        if (pipeline.PipelineElements[0] == command) return [];
        if (_listed is not null) return [.. _listed.Select(Below)];
        return pipeline.PipelineElements[0] is CommandExpressionAst first && pipeline.PipelineElements[1] == command
            ? words.Read(first.Expression)
            : [];
    }
}
