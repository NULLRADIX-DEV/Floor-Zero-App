using System.Text.RegularExpressions;

namespace FloorZero.Core.Guarding;

internal sealed class ShellExpander(ShellFindings findings)
{
    private static readonly HashSet<string> Shells = ["bash", "sh", "dash", "zsh", "ksh"];
    private static readonly HashSet<string> Unreadable =
    [
        "cmd", "powershell", "pwsh", "eval", "iex", "invoke-expression", "wsl", "fish", "csh", "tcsh",
        "coproc", "builtin", "trap", "alias", "tmux", "screen", "setsid", "stdbuf", "ionice", "doas", "su", "busybox", "watch", "script", "parallel", "chroot", "unshare", "flock", "strace",
    ];

    internal static readonly HashSet<string> ReservedWords = ["{", "}", "!", "if", "then", "else", "elif", "fi", "for", "while", "until", "do", "done", "case", "esac", "select", "function", "[["];
    internal static readonly string[] Judged = ["git", "gh", "claude", "docker", "docker-compose", "podman", "podman-compose"];
    private static readonly HashSet<string> Opaque = [.. Shells, .. Unreadable, "ssh", .. Judged];
    private static readonly HashSet<string> HarmlessSshKeys = new(
        ["StrictHostKeyChecking", "BatchMode", "ConnectTimeout", "ServerAliveInterval", "ServerAliveCountMax", "UserKnownHostsFile", "LogLevel", "IdentitiesOnly", "ConnectionAttempts", "Port", "User", "IdentityFile", "ForwardAgent", "Compression"],
        StringComparer.OrdinalIgnoreCase);

    private static readonly Regex ShellFlags = new(@"^-(?:[leux]+c?|c)$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
    private static readonly OptionSet SshOptions = OptionSet.Strict(
        "-p -i -l -o -J -L -R -D -b -c -E -e -I -m -O -Q -S -W -w -B", "-4 -6 -A -a -C -f -g -K -k -M -N -n -q -s -T -t -V -v -X -x -Y -y -G");

    public void Expand(ShellCall call, int depth)
    {
        for (var step = 0; step < 16; step++)
        {
            if (call.ExtraDynamic && (Opaque.Contains(call.Name) || Interpreters.IsInterpreter(call.Name)))
            {
                findings.Unclear.Add($"{call.Name} nach xargs oder find -exec ist nicht lesbar, schreibe die Argumente aus");
                Emit(call);
                return;
            }

            if (call.Name is "cd" or "pushd" or "popd" or "dirs")
            {
                findings.Unclear.Add("cd steht nur allein am Anfang eines Befehls, zum Beispiel cd src && ls");
                return;
            }

            if (PrefixPrograms.Find(call.Name, call.Arguments) is { } prefix)
            {
                if (Strip(call, prefix) is not { } inner) return;
                call = inner;
                continue;
            }

            if (Shells.Contains(call.Name)) ExpandShell(call, depth);
            else if (Unreadable.Contains(call.Name)) findings.Unclear.Add($"{call.Name} ist nicht lesbar, schreibe die Befehle direkt");
            else if (call.Name is "source" or "." && (call.Arguments.Any(a => a.Dynamic) || Interpreters.ReadsStdin(call.Arguments))) findings.Unclear.Add("source braucht eine ausgeschriebene Datei, keine Eingabe aus einer Pipe");
            else if (call.Name == "ssh") ExpandSsh(call, depth);
            else if (call.Input is not null && (Interpreters.IsInterpreter(call.Name) || SqlClients.IsClient(call.Name))) ExpandFedProgram(call);
            else if (Interpreters.IsInterpreter(call.Name) && (Interpreters.ReadsStdin(call.Arguments) || Interpreters.ReadsPipe(call) || call.Arguments.All(a => a.Text is "-i" or "-I"))) findings.Unclear.Add($"{call.Name} liest das Programm von der Eingabe, schreibe eine Datei oder -c 'text'");
            else if (call.Name == "find") ExpandFind(call, depth);
            else if (DockerCommand.IsName(call.Name)) ExpandDocker(call, depth);
            else if (ElsewherePrograms.Clusters.Contains(call.Name)) ExpandCluster(call, depth);
            else Emit(call);
            return;
        }

        findings.Unclear.Add("Zu viele Hilfsprogramme hintereinander");
    }

    public ShellCall Emit(ShellCall call)
    {
        call = call with { Stale = findings.Stale };
        findings.Calls.Add(call);
        StrictPrograms.Inspect(call, findings);
        SafetyTexts.Collect(call, findings);
        return call;
    }

    private ShellCall? Strip(ShellCall call, PrefixProgram prefix)
    {
        var args = prefix.Sub is null or "*" ? call.Arguments : call.Arguments.Skip(1).ToList();
        var parsed = OptionReader.Read(args, prefix.Options, leadingOnly: true);
        if (parsed.Unknown.Count > 0)
        {
            findings.Unclear.Add($"Die Option {parsed.Unknown[0]} von {prefix.Name} ist nicht bekannt, schreibe den Befehl ohne {prefix.Name}");
            return null;
        }

        if (call.Name == "command" && parsed.Has("-v", "-V")) return null;
        var rest = parsed.Rest.Skip(prefix.SkipPositionals).ToList();
        List<ShellWord> assigned = [];
        while (prefix.Assignments && rest.Count > 0 && ForbiddenVariables.NameOf(rest[0].Text) is { } name)
        {
            ForbiddenVariables.Check(name);
            var value = new ShellWord(rest[0].Text[(rest[0].Text.IndexOf('=') + 1)..], rest[0].Dynamic, rest[0].Glob);
            findings.Note(rest[0].Text, value, [call.Folder]);
            assigned.Add(value);
            rest.RemoveAt(0);
        }

        if (rest.Count > 0) findings.Prefixed.AddRange(assigned.Select(value => new PathValue(value, call.Folder)));

        if (prefix.Words is not null && rest.Count > 0 && prefix.Words.Split(' ').Contains(rest[0].Text)) rest.RemoveAt(0);
        if (rest.Count == 0)
        {
            findings.Unclear.Add(prefix.EmptyHint ?? $"{prefix.Name} braucht ein Programm dahinter, schreibe den Befehl ausgeschrieben");
            return null;
        }

        if (rest[0].Dynamic || rest[0].Glob || ReservedWords.Contains(rest[0].Text))
        {
            findings.Unclear.Add($"Hinter {prefix.Name} muss ein ausgeschriebenes Programm stehen, ohne Variablen, Platzhalter und Schlüsselwörter");
            return null;
        }

        return new ShellCall(prefix.Package ? PackageProgram(rest[0].Text) : rest[0].Text, rest.Skip(1).ToList())
        {
            Folder = call.Folder,
            Remote = call.Remote,
            ExtraDynamic = call.ExtraDynamic || prefix.ExtraDynamic,
            Input = call.Input,
            Piped = call.Piped,
            FromFile = call.FromFile,
        };
    }

    private static string PackageProgram(string package)
    {
        var at = package.IndexOf('@', 1);
        var name = at < 0 ? package : package[..at];
        return name is "@anthropic-ai/claude-code" ? "claude" : name;
    }

    private void ExpandShell(ShellCall call, int depth)
    {
        var args = call.Arguments;
        var index = 0;
        var hasScript = false;
        for (; index < args.Count; index++)
        {
            var text = args[index].Text;
            if (args[index].Dynamic || args[index].Glob || !(text.StartsWith('-') || text.StartsWith('+')) || text.Length < 2 || text == "--") break;
            if (!ShellFlags.IsMatch(text))
            {
                findings.Unclear.Add($"Die Option {text} von {call.Name} ist nicht lesbar, benutze {call.Name} -c 'befehl'");
                return;
            }

            if (text.EndsWith('c'))
            {
                hasScript = true;
                index++;
                break;
            }
        }

        if (call.Input is not null)
        {
            findings.Unclear.Add($"{call.Name} mit Heredoc oder here-string ist nicht lesbar, benutze {call.Name} -c 'befehl' ohne Eingabe");
            return;
        }

        if (!hasScript)
        {
            if (index < args.Count && args[index].Text == "--") index++;
            if (index < args.Count && (args[index].Dynamic || args[index].Glob))
            {
                findings.Unclear.Add($"Das Skript von {call.Name} muss ausgeschrieben sein, ohne Variablen und Platzhalter");
                return;
            }

            if (index >= args.Count || Interpreters.IsStdinMarker(args[index].Text)) findings.Unclear.Add($"{call.Name} liest von der Eingabe, benutze {call.Name} -c 'befehl'");
            else Emit(call);
            return;
        }

        if (index >= args.Count || args[index].Dynamic || args.Count > index + 1)
        {
            findings.Unclear.Add($"{call.Name} -c braucht genau einen ausgeschriebenen Text in einfachen Anführungszeichen");
            return;
        }

        Nested(args[index].Text, call.Folder, call.Remote, depth);
    }

    private void ExpandFedProgram(ShellCall call)
    {
        call = Emit(call);
        if (!call.DropsSql)
            findings.Unclear.Add($"{call.Name} mit Heredoc oder here-string ist nicht lesbar, schreibe den Text als Argument oder in eine Datei");
    }

    private void ExpandSsh(ShellCall call, int depth)
    {
        Emit(call);
        var parsed = OptionReader.Read(call.Arguments, SshOptions, leadingOnly: true);
        if (parsed.Unknown.Count > 0)
        {
            findings.Unclear.Add($"Die Option {parsed.Unknown[0]} von ssh ist nicht bekannt");
            return;
        }

        foreach (var option in parsed.ValuesOf("-o"))
        {
            var key = option.Text.Split(['=', ' '], 2)[0];
            if (option.Dynamic || !HarmlessSshKeys.Contains(key)) findings.Unclear.Add($"ssh -o {key} ist nicht erlaubt");
        }

        if (call.Input is not null || call.Piped is not null || call.FromFile) findings.Unclear.Add("ssh mit Heredoc, here-string oder Eingabe aus einer Pipe ist nicht lesbar, schreibe den Befehl hinter den Host");
        var command = parsed.Rest.Skip(1).ToList();
        if (command.Count == 0) return;
        if (command.Any(w => w.Dynamic)) findings.Unclear.Add("ssh braucht einen ausgeschriebenen Befehl");
        else Nested(string.Join(' ', command.Select(w => w.Text)), null, remote: true, depth);
    }

    private void ExpandFind(ShellCall call, int depth)
    {
        Emit(call);
        var args = call.Arguments;
        var starts = args.TakeWhile(a => !a.Text.StartsWith('-') && a.Text is not ("(" or "!")).ToList();
        if (starts.Count == 0) starts.Add(new ShellWord("."));
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i].Text is not ("-exec" or "-execdir" or "-ok" or "-okdir")) continue;
            var end = i + 1;
            while (end < args.Count && args[end].Text is not (";" or "+")) end++;
            var inner = args.Skip(i + 1).Take(end - i - 1).ToList();
            i = end;
            if (inner.Count == 0) continue;
            if (inner[0].Dynamic || inner.Any(w => w.Glob)) findings.Unclear.Add("Der Programmname und seine Argumente müssen ausgeschrieben sein, ohne Variablen und Platzhalter");
            else Expand(Exec(call, inner, starts), depth);
        }
    }

    private static ShellCall Exec(ShellCall find, List<ShellWord> inner, List<ShellWord> starts)
    {
        var below = inner.Any(w => w.Text == "{}");
        var words = below ? inner.Skip(1).SelectMany(w => w.Text == "{}" ? starts : [w]).ToList() : inner.Skip(1).ToList();
        return new ShellCall(inner[0].Text, words) { Folder = find.Folder, Remote = find.Remote, ExtraDynamic = true, Below = below };
    }

    private void ExpandDocker(ShellCall call, int depth)
    {
        call = Emit(call);
        call.Docker = DockerCommand.Parse(call, findings);
        if (call.Docker is not { Inner.Count: > 0 } docker || TooDeep(depth)) return;
        foreach (var inner in docker.Inner) Expand(inner, depth + 1);
    }

    // The command in a pod runs like one on another machine
    private void ExpandCluster(ShellCall call, int depth)
    {
        Emit(call);
        if (CloudCalls.Command(call) is not ["exec" or "rsh", ..] words) return;
        var dashes = call.Arguments.TakeWhile(a => a.Text != "--").Count();
        // oc rsh takes the command behind the pod without dashes
        var inner = dashes < call.Arguments.Count ? call.Arguments.Skip(dashes + 1).ToList()
            : words is ["rsh", var pod, ..] ? call.Arguments.SkipWhile(a => a.Text != pod).Skip(1).ToList()
            : [];
        if (inner.Count == 0) return;

        if (inner[0].Dynamic || inner[0].Glob) findings.Unclear.Add("Der Programmname im Container muss ausgeschrieben sein");
        else if (!TooDeep(depth)) Expand(new ShellCall(inner[0].Text, inner.Skip(1).ToList()) { Remote = true, Input = call.Input, Piped = call.Piped, FromFile = call.FromFile }, depth + 1);
    }

    private void Nested(string text, string? folder, bool remote, int depth)
    {
        if (TooDeep(depth)) return;
        ShellAnalyzer.Run(text, folder, remote, depth + 1, findings);
    }

    private bool TooDeep(int depth)
    {
        if (depth < ShellLimits.MaxDepth) return false;
        findings.Unclear.Add("Zu tief verschachtelt");
        return true;
    }
}
