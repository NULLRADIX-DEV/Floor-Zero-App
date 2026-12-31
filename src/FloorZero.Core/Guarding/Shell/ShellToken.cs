namespace FloorZero.Core.Guarding;

public enum TokenKind { Word, Separator, Open, Close, Redirect, HereDoc }

public sealed record ShellToken(TokenKind Kind, string Text, bool Dynamic = false, IReadOnlyList<IReadOnlyList<ShellToken>>? Substitutions = null, bool Glob = false)
{
    public ShellWord ToWord() => new(Text, Dynamic, Glob);
}
