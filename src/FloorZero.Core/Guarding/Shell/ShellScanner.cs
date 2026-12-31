using System.Text;

namespace FloorZero.Core.Guarding;

internal sealed class ShellScanner
{
    private readonly string _text;
    private int _pos;
    private int _words;

    private ShellScanner(string text) => _text = text;

    public static IReadOnlyList<ShellToken> Scan(string text) => new ShellScanner(text).ReadList(0, inSubstitution: false);

    private List<ShellToken> ReadList(int depth, bool inSubstitution)
    {
        var tokens = new List<ShellToken>();
        var heredocs = new List<(string Delimiter, bool StripTabs, int Index)>();
        while (_pos < _text.Length)
        {
            var c = _text[_pos];
            switch (c)
            {
                case ' ' or '\t':
                    _pos++;
                    break;
                case '\n':
                    tokens.Add(new ShellToken(TokenKind.Separator, "\n"));
                    _pos++;
                    ReadHeredocBodies(tokens, heredocs);
                    break;
                case '#':
                    while (_pos < _text.Length && _text[_pos] != '\n') _pos++;
                    break;
                case '\\' when Peek(1) == '\n':
                    _pos += 2;
                    break;
                case ';':
                    tokens.Add(new ShellToken(TokenKind.Separator, Peek(1) == ';' ? ";;" : ";"));
                    _pos += Peek(1) == ';' ? 2 : 1;
                    break;
                case '&' when Peek(1) == '>':
                    tokens.Add(ReadRedirect(string.Empty));
                    break;
                case '&':
                    tokens.Add(new ShellToken(TokenKind.Separator, Peek(1) == '&' ? "&&" : "&"));
                    _pos += Peek(1) == '&' ? 2 : 1;
                    break;
                case '|':
                    tokens.Add(new ShellToken(TokenKind.Separator, Peek(1) == '|' ? "||" : "|"));
                    _pos += Peek(1) is '|' or '&' ? 2 : 1;
                    break;
                case '(':
                    tokens.Add(new ShellToken(TokenKind.Open, "("));
                    _pos++;
                    break;
                case ')':
                    _pos++;
                    if (inSubstitution)
                    {
                        if (heredocs.Count > 0) throw new UnclearException("Heredoc ohne Ende");
                        return tokens;
                    }

                    tokens.Add(new ShellToken(TokenKind.Close, ")"));
                    break;
                case '<' or '>':
                    AddRedirect(tokens, heredocs, string.Empty);
                    break;
                default:
                    if (char.IsAsciiDigit(c) && FdRedirectAt(_pos) is { } fd)
                    {
                        _pos += fd.Length;
                        AddRedirect(tokens, heredocs, fd);
                        break;
                    }

                    CountWord();
                    tokens.Add(ReadWord(depth));
                    break;
            }
        }

        if (inSubstitution) throw new UnclearException("Befehlsersetzung ohne Ende");
        if (heredocs.Count > 0) throw new UnclearException("Heredoc ohne Ende");
        return tokens;
    }

    private void AddRedirect(List<ShellToken> tokens, List<(string, bool, int)> heredocs, string fd)
    {
        var token = ReadRedirect(fd);
        tokens.Add(token);
        var op = token.Text.TrimStart("0123456789".ToCharArray());
        if (op is not ("<<" or "<<-")) return;
        while (_pos < _text.Length && _text[_pos] is ' ' or '\t') _pos++;
        var delimiter = ReadDelimiter();
        tokens.Add(new ShellToken(TokenKind.HereDoc, string.Empty));
        heredocs.Add((delimiter, op == "<<-", tokens.Count - 1));
    }

    private ShellToken ReadRedirect(string fd)
    {
        var start = _pos;
        if (_text[_pos] == '&') _pos++;
        var op = _text[_pos];
        _pos++;
        if (_pos < _text.Length)
        {
            if (op == '>' && _text[_pos] is '>' or '|' or '&') _pos++;
            else if (op == '<' && _text[_pos] == '<') _pos += Peek(1) is '<' or '-' ? 2 : 1;
            else if (op == '<' && _text[_pos] == '&') _pos++;
            else if (op == '<' && _text[_pos] is '>' or '(' || op == '>' && _text[_pos] == '(') throw new UnclearException("Prozessersetzung und <> sind nicht lesbar, benutze eine Datei");
        }

        return new ShellToken(TokenKind.Redirect, fd + _text[start.._pos]);
    }

    private string? FdRedirectAt(int index)
    {
        var end = index;
        while (end < _text.Length && char.IsAsciiDigit(_text[end])) end++;
        return end < _text.Length && _text[end] is '<' or '>' ? _text[index..end] : null;
    }

    private string ReadDelimiter()
    {
        const string hint = "Heredoc-Begrenzer in Anführungszeichen schreiben, nur Buchstaben, Ziffern und _, zum Beispiel <<'EOF'";
        if (_pos >= _text.Length || _text[_pos] is not ('\'' or '"')) throw new UnclearException(hint);
        var close = _text.IndexOf(_text[_pos], _pos + 1);
        if (close < 0) throw new UnclearException("Anführungszeichen ohne Ende");
        var delimiter = _text[(_pos + 1)..close];
        _pos = close + 1;
        if (delimiter.Length == 0 || !delimiter.All(c => char.IsAsciiLetterOrDigit(c) || c == '_') || _pos < _text.Length && !IsBoundary(_text[_pos]))
            throw new UnclearException(hint);
        return delimiter;
    }

    private void ReadHeredocBodies(List<ShellToken> tokens, List<(string Delimiter, bool StripTabs, int Index)> heredocs)
    {
        foreach (var (delimiter, stripTabs, index) in heredocs)
        {
            var body = new StringBuilder();
            while (true)
            {
                if (_pos >= _text.Length) throw new UnclearException("Heredoc ohne Ende");
                var end = _text.IndexOf('\n', _pos);
                var line = end < 0 ? _text[_pos..] : _text[_pos..end];
                _pos = end < 0 ? _text.Length : end + 1;
                if ((stripTabs ? line.TrimStart('\t') : line) == delimiter) break;
                body.Append(line).Append('\n');
            }

            tokens[index] = new ShellToken(TokenKind.HereDoc, body.ToString());
        }

        heredocs.Clear();
    }

    private ShellToken ReadWord(int depth)
    {
        var sb = new StringBuilder();
        var dynamic = false;
        var glob = false;
        var start = _pos;
        var subs = new List<IReadOnlyList<ShellToken>>();
        if (_text[_pos] == '~')
        {
            if (_pos + 1 < _text.Length && _text[_pos + 1] != '/' && !IsBoundary(_text[_pos + 1]))
                throw new UnclearException("~name, ~+ und ~- sind nicht lesbar, schreibe den Pfad aus");
            if (ShellVariables.Home() is not { } home)
            {
                sb.Append('~');
                dynamic = true;
            }
            else
            {
                sb.Append(home);
            }

            _pos++;
        }

        while (_pos < _text.Length && !IsBoundary(_text[_pos]))
        {
            var c = _text[_pos];
            switch (c)
            {
                case '\\':
                    if (_pos + 1 >= _text.Length) throw new UnclearException("Ein Backslash am Ende des Befehls ist nicht lesbar");
                    if (_text[_pos + 1] != '\n') sb.Append(_text[_pos + 1]);
                    _pos += 2;
                    break;
                case '\'':
                    var close = _text.IndexOf('\'', _pos + 1);
                    if (close < 0) throw new UnclearException("Anführungszeichen ohne Ende");
                    sb.Append(_text, _pos + 1, close - _pos - 1);
                    _pos = close + 1;
                    break;
                case '"':
                    _pos++;
                    dynamic |= ReadDoubleQuoted(sb, subs, depth);
                    break;
                case '`':
                    throw new UnclearException("Backticks sind nicht lesbar, benutze $(...)");
                case '$':
                    dynamic |= ReadDollar(sb, subs, depth, quoted: false);
                    break;
                default:
                    glob |= c is '*' or '?' or '[' or '{';
                    sb.Append(c);
                    _pos++;
                    break;
            }
        }

        if (glob && _text[start.._pos] is "[" or "[[" or "{" or "{}") glob = false;
        return new ShellToken(TokenKind.Word, sb.ToString(), dynamic, subs.Count == 0 ? null : subs, glob);
    }

    private bool ReadDoubleQuoted(StringBuilder sb, List<IReadOnlyList<ShellToken>> subs, int depth)
    {
        var dynamic = false;
        while (true)
        {
            if (_pos >= _text.Length) throw new UnclearException("Anführungszeichen ohne Ende");
            var c = _text[_pos];
            switch (c)
            {
                case '"':
                    _pos++;
                    return dynamic;
                case '\\' when _pos + 1 < _text.Length:
                    var next = _text[_pos + 1];
                    if (next is not ('$' or '"' or '\\' or '`' or '\n')) sb.Append('\\');
                    if (next != '\n') sb.Append(next);
                    _pos += 2;
                    break;
                case '`':
                    throw new UnclearException("Backticks sind nicht lesbar, benutze $(...)");
                case '$':
                    dynamic |= ReadDollar(sb, subs, depth, quoted: true);
                    break;
                default:
                    sb.Append(c);
                    _pos++;
                    break;
            }
        }
    }

    private bool ReadDollar(StringBuilder sb, List<IReadOnlyList<ShellToken>> subs, int depth, bool quoted)
    {
        var next = Peek(1);
        if (!quoted && next is '\'' or '"') throw new UnclearException("$'...' und $\"...\" sind nicht lesbar, schreibe den Text in einfachen Anführungszeichen");
        if (next == '(')
        {
            if (Peek(2) == '(') return SkipArithmetic(sb);
            if (depth + 1 > ShellLimits.MaxDepth) throw new UnclearException("Zu tief verschachtelt");
            _pos += 2;
            subs.Add(ReadList(depth + 1, inSubstitution: true));
            sb.Append("$(...)");
            return true;
        }

        if (next == '{')
        {
            var close = _text.IndexOf('}', _pos);
            var inner = close < 0 ? string.Empty : _text[(_pos + 2)..close];
            if (inner.Length == 0 || !(char.IsAsciiLetter(inner[0]) || inner[0] == '_') || !inner.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
                throw new UnclearException("Nur ${NAME} ist lesbar, schreibe den Wert ohne ${...:-...}");
            _pos = close + 1;
            return AppendVariable(sb, inner);
        }

        if (char.IsAsciiLetter(next) || next == '_')
        {
            var end = _pos + 1;
            while (end < _text.Length && (char.IsAsciiLetterOrDigit(_text[end]) || _text[end] == '_')) end++;
            var name = _text[(_pos + 1)..end];
            _pos = end;
            return AppendVariable(sb, name);
        }

        if (char.IsAsciiDigit(next) || next is '?' or '#' or '@' or '*' or '$' or '!' or '-')
        {
            sb.Append('$').Append(next);
            _pos += 2;
            return true;
        }

        sb.Append('$');
        _pos++;
        return false;
    }

    private static bool AppendVariable(StringBuilder sb, string name)
    {
        if (ShellVariables.Value(name) is { } value)
        {
            sb.Append(value);
            return false;
        }

        sb.Append('$').Append(name);
        return true;
    }

    private bool SkipArithmetic(StringBuilder sb)
    {
        var level = 0;
        for (var end = _pos + 3; end < _text.Length; end++)
        {
            var c = _text[end];
            if (c == '(')
            {
                level++;
            }
            else if (c == ')')
            {
                if (level == 0)
                {
                    if (Peek(end + 1 - _pos) != ')') break;
                    _pos = end + 2;
                    sb.Append("$((...))");
                    return true;
                }

                level--;
            }
            else if (!(char.IsAsciiLetterOrDigit(c) || c is '_' or ' ' or '\t' or '+' or '-' or '*' or '/' or '%' or '<' or '>' or '=' or '!' or '&' or '|' or '?' or ':' or ',' or '.'))
            {
                break;
            }
        }

        throw new UnclearException("Rechnungen mit $((...)) dürfen nur Zahlen, Namen und Rechenzeichen enthalten");
    }

    private void CountWord()
    {
        if (++_words > ShellLimits.MaxWords) throw new UnclearException("Der Befehl hat zu viele Wörter");
    }

    private char Peek(int offset) => _pos + offset < _text.Length ? _text[_pos + offset] : '\0';

    private static bool IsBoundary(char c) => c is ' ' or '\t' or '\n' or ';' or '&' or '|' or '(' or ')' or '<' or '>';
}
