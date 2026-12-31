namespace FloorZero.Core.Guarding;

internal sealed class ShellParser(ShellFindings findings, ShellExpander expander)
{
    internal static readonly HashSet<string> ControlWords = ["do", "then", "else", "elif", "if", "while", "!", "time"];

    private sealed class Pending
    {
        public List<ShellToken> Words { get; } = [];

        public List<(string Op, ShellToken Target)> Redirects { get; } = [];
    }

    public void Parse(IReadOnlyList<ShellToken> tokens, ShellState state, int depth)
    {
        var index = 0;
        ParseList(tokens, ref index, state, depth, untilClose: false);
    }

    private void ParseList(IReadOnlyList<ShellToken> tokens, ref int index, ShellState state, int depth, bool untilClose)
    {
        var pending = new Pending();
        while (index < tokens.Count)
        {
            var token = tokens[index++];
            switch (token.Kind)
            {
                case TokenKind.Word:
                    pending.Words.Add(token);
                    break;
                case TokenKind.Redirect:
                    if (index < tokens.Count && tokens[index].Kind is TokenKind.Word or TokenKind.HereDoc) pending.Redirects.Add((token.Text, tokens[index++]));
                    else findings.Unclear.Add("Umleitung ohne Ziel");
                    break;
                case TokenKind.Open:
                    if (state.Loops > 0) state.LoopGroups = true;
                    if (pending.Words.Any(w => !ControlWords.Contains(w.Text))) findings.Unclear.Add("Funktionen sind nicht lesbar, schreibe die Befehle einzeln");
                    var blockInput = state.Piped ?? state.BlockInput;
                    Flush(pending, ";", state, depth);
                    if (depth + 1 > ShellLimits.MaxDepth)
                    {
                        findings.Unclear.Add("Zu tief verschachtelt");
                        SkipGroup(tokens, ref index);
                    }
                    else
                    {
                        var group = state.Copy();
                        group.BlockInput = blockInput;
                        ParseList(tokens, ref index, group, depth + 1, untilClose: true);
                    }

                    break;
                case TokenKind.Close:
                    Flush(pending, ")", state, depth);
                    if (untilClose) return;
                    break;
                case TokenKind.Separator:
                    Flush(pending, token.Text, state, depth);
                    break;
            }
        }

        Flush(pending, "\n", state, depth);
        if (untilClose) findings.Unclear.Add("Klammer ohne Ende");
    }

    private static void SkipGroup(IReadOnlyList<ShellToken> tokens, ref int index)
    {
        var level = 1;
        while (index < tokens.Count && level > 0)
        {
            level += tokens[index].Kind == TokenKind.Open ? 1 : tokens[index].Kind == TokenKind.Close ? -1 : 0;
            index++;
        }
    }

    private void Flush(Pending pending, string separator, ShellState state, int depth)
    {
        var empty = pending.Words.Count == 0 && pending.Redirects.Count == 0;
        var piped = string.Join(' ', pending.Words.Select(w => w.Text).Concat(pending.Redirects.Select(r => r.Target.Text)));
        try
        {
            if (pending.Words.Count > 0 || pending.Redirects.Count > 0) Run(pending, state, depth);
        }
        catch (UnclearException e)
        {
            findings.Unclear.Add(e.Message);
        }

        pending.Words.Clear();
        pending.Redirects.Clear();
        state.Piped = separator == "|" ? state.Piped + " " + piped : empty && separator == "\n" ? state.Piped : null;
        if (separator != "&&" && state.ChainBefore is { } before)
        {
            state.Fresh = [.. state.Folders];
            state.Folders = [.. before.Union(state.Folders)];
            state.ChainBefore = null;
            if (state.Folders.Count > ShellState.MaxFolders)
            {
                findings.Unclear.Add("Nach cd ist der Ordner nicht eindeutig, benutze cd nur mit && und dem Befehl dahinter, zum Beispiel cd src && ls");
                state.Folders = [.. state.Folders.Take(ShellState.MaxFolders)];
            }
        }
    }

    private void Run(Pending pending, ShellState state, int depth)
    {
        foreach (var word in pending.Words.Concat(pending.Redirects.Select(r => r.Target))) Absorb(word, state, depth);
        var words = pending.Words;
        if (StripKeywords(words, state)) return;
        List<ShellWord> assigned = [];
        while (words.Count > 0 && ForbiddenVariables.NameOf(words[0].Text) is { } name)
        {
            ForbiddenVariables.Check(name);
            var value = new ShellWord(words[0].Text[(words[0].Text.IndexOf('=') + 1)..], words[0].Dynamic, words[0].Glob);
            Note(words[0], value, state);
            assigned.Add(value);
            words.RemoveAt(0);
        }

        if (words.Count > 0) findings.Prefixed.AddRange(assigned.SelectMany(value => state.Folders.Select(folder => new PathValue(value, folder))));

        var (outputs, inputs, input) = Redirections(pending.Redirects);
        if (outputs.Count > 0 || inputs.Count > 0)
        {
            var redirectOnly = new ShellCall(string.Empty, []) { Remote = state.Remote, Outputs = outputs, Inputs = inputs };
            Emit(redirectOnly, state, depth);
        }

        if (words.Count == 0) return;
        if (words[0].Dynamic || words[0].Glob) throw new UnclearException("Der Programmname muss ausgeschrieben sein, ohne Variablen und Platzhalter");
        var call = new ShellCall(words[0].Text, words.Skip(1).Select(w => w.ToWord()).ToList()) { Remote = state.Remote, Input = input, Piped = state.Piped ?? state.BlockInput, FromFile = inputs.Any(i => i.Text != "/dev/null") };
        if (call.Name == "export")
        {
            ForbiddenVariables.CheckExport(call.Arguments);
            foreach (var token in words.Skip(1)) Note(token, new ShellWord(token.Text[(token.Text.IndexOf('=') + 1)..], token.Dynamic, token.Glob), state);
        }
        else if (ForbiddenVariables.IsUnreadableBuiltin(call)) throw new UnclearException(ForbiddenVariables.UnreadableHint(call.Name));
        else if (call.Name == "[[") throw new UnclearException("[[ ]] ist nicht lesbar, benutze [ ] zum Beispiel [ -f datei ]");
        else if (call.Name == "printf" && call.Arguments.Any(a => a.Text == "-v")) throw new UnclearException(ForbiddenVariables.UnreadableHint(call.Name));
        if (call.Name is "pushd" or "popd" or "dirs") throw new UnclearException("pushd und popd sind nicht lesbar, benutze cd mit einem Pfad");
        if (call.Name == "cd")
        {
            ChangeFolder(call, state, depth);
            return;
        }

        Emit(call, state, depth);
    }

    private void Emit(ShellCall call, ShellState state, int depth)
    {
        if (state.Loops > 0) state.LoopBody.Add(call);
        foreach (var folder in state.Folders)
        {
            findings.Stale = state.Fresh is not null && !state.Fresh.Contains(folder);
            Expand(call, folder, depth);
        }

        findings.Stale = false;
    }

    private void Expand(ShellCall call, string? folder, int depth)
    {
        if (findings.Calls.Count > ShellLimits.MaxCalls)
        {
            if (!findings.TooManyCalls) findings.Unclear.Add("Zu viele Aufrufe in Schleifen, benutze weniger cd");
            findings.TooManyCalls = true;
            return;
        }

        if (call.Name.Length == 0) findings.Calls.Add(call with { Folder = folder });
        else expander.Expand(call with { Folder = folder }, depth);
    }

    private void ChangeFolder(ShellCall call, ShellState state, int depth)
    {
        var before = state.Folders;
        foreach (var folder in before) findings.Calls.Add(call with { Folder = folder });
        if (state.Remote) return;
        var target = call.Arguments.Where(a => a.Text is not ("-L" or "-P")).ToList();
        if (target.Count != 1 || target[0].Dynamic || target[0].Text == "-")
            throw new UnclearException("cd braucht genau einen ausgeschriebenen Pfad, zum Beispiel cd src");
        var absolute = ShellPath.Resolve(target[0].Text, null).Kind == PathKind.Path;
        if (state.Loops > 0 && !absolute)
            throw new UnclearException("cd mit einem relativen Pfad in einer Schleife ist nicht lesbar, benutze eine Untershell, zum Beispiel ( cd x && ... )");
        if (state.Loops > 0 && state.LoopGroups)
            throw new UnclearException("cd in einer Schleife mit Klammern oder $( ) ist nicht lesbar, benutze cd vor der Schleife");
        List<string?> next = [];
        foreach (var folder in before)
        {
            var resolved = ShellPath.Resolve(target[0].Text, folder);
            if (resolved.Hint is not null) throw new UnclearException(resolved.Hint);
            next.Add(resolved.Path);
        }

        state.ChainBefore = [.. (state.ChainBefore ?? []).Union(before)];
        state.Folders = [.. next.Distinct()];
        state.Fresh = null;
        if (state.Loops > 0) ReplayLoop(state, state.Folders.Except(before).ToList(), depth);
    }

    private void ReplayLoop(ShellState state, List<string?> added, int depth)
    {
        foreach (var folder in added)
        {
            foreach (var call in state.LoopBody) Expand(call, folder, depth);
            findings.Values.AddRange(state.LoopValues.Select(value => new PathValue(value, folder)));
        }
    }

    private void Note(ShellToken token, ShellWord value, ShellState state)
    {
        findings.Note(token.Text, value, state.Folders);
        if (state.Loops > 0) state.LoopValues.Add(value);
    }

    private void Absorb(ShellToken word, ShellState state, int depth)
    {
        if (word.Substitutions is null) return;
        if (state.Loops > 0) state.LoopGroups = true;
        foreach (var sub in word.Substitutions) Parse(sub, state.Copy(), depth + 1);
    }

    private static void OpenBlock(ShellState state)
    {
        if (state.BlockInput is null && state.Piped is not null) (state.BlockInput, state.BlockInputDepth) = (state.Piped, state.OpenBlocks);
        state.OpenBlocks++;
    }

    private static void CloseBlock(ShellState state)
    {
        state.OpenBlocks--;
        if (state.OpenBlocks == state.BlockInputDepth) (state.BlockInput, state.BlockInputDepth) = (null, -1);
    }

    private static void EnterLoop(ShellState state) => state.Loops++;

    private bool StripKeywords(List<ShellToken> words, ShellState state)
    {
        while (words.Count > 0 && words[0].Kind == TokenKind.Word && !words[0].Dynamic)
        {
            switch (words[0].Text)
            {
                case "while":
                    OpenBlock(state);
                    EnterLoop(state);
                    break;
                case "for":
                    if (words.Count > 1) ForbiddenVariables.Check(words[1].Text);
                    OpenBlock(state);
                    EnterLoop(state);
                    foreach (var item in words.Skip(words.Count > 2 && words[2].Text == "in" ? 3 : 2)) Note(item, item.ToWord(), state);
                    words.Clear();
                    return true;
                case "time":
                    if (words.Count > 1 && words[1].Text == "-p") words.RemoveAt(1);
                    break;
                case "case" or "select" or "until": throw new UnclearException($"{words[0].Text} ist nicht lesbar, benutze if, for oder while");
                case "done":
                    CloseBlock(state);
                    state.Loops = Math.Max(0, state.Loops - 1);
                    if (state.Loops == 0) state.EndLoop();
                    break;
                case "if" or "{":
                    OpenBlock(state);
                    break;
                case "fi" or "}":
                    CloseBlock(state);
                    break;
                case "elif" or "then" or "else" or "do" or "!" or "in": break;
                case "function": throw new UnclearException("Funktionen sind nicht lesbar, schreibe die Befehle einzeln");
                default: return false;
            }

            words.RemoveAt(0);
        }

        return false;
    }

    private static (List<ShellWord> Outputs, List<ShellWord> Inputs, string? Input) Redirections(List<(string Op, ShellToken Target)> redirects)
    {
        List<ShellWord> outputs = [], inputs = [];
        string? input = null;
        foreach (var (op, target) in redirects)
        {
            var kind = op.TrimStart("0123456789&".ToCharArray());
            if (target.Kind == TokenKind.HereDoc || kind is "<<<" or "<<" or "<<-") input += target.Text + "\n";
            else if (kind.Contains('>') && kind.EndsWith('&') && target.Text.Length > 0 && target.Text.All(char.IsAsciiDigit)) continue;
            else if (kind.Contains('>') && kind.EndsWith('&') && target.Text.StartsWith('-')) throw new UnclearException("Umleitungen mit >&- sind nicht lesbar, schreibe zum Beispiel 2>&1");
            else if (kind.StartsWith('>') || op.StartsWith('&')) outputs.Add(target.ToWord());
            else if (kind == "<") inputs.Add(target.ToWord());
        }

        return (outputs, inputs, input);
    }
}
