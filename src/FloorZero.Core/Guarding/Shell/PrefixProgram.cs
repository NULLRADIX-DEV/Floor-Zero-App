namespace FloorZero.Core.Guarding;

internal sealed record PrefixProgram(string Name, string? Sub, OptionSet Options, int SkipPositionals = 0, bool ExtraDynamic = false, bool Assignments = false, string? Words = null, string? EmptyHint = null, bool Package = false);

internal static class PrefixPrograms
{
    private static readonly PrefixProgram[] All =
    [
        new("env", null, OptionSet.Strict("-u --unset", "-i -0 -v --ignore-environment --null"), Assignments: true, EmptyHint: "env ohne Befehl listet die Umgebung auf, benutze printenv X, mit dem Namen der Variablen"),
        new("winpty", null, OptionSet.Strict(string.Empty, "-Xallow-non-tty -Xplain --showkey -V --version")),
        new("sudo", null, OptionSet.Strict("-u --user -g --group -h --host -p --prompt -r --role -t --type -C", "-E -H -n -k -K -b -A -S -P --preserve-env --non-interactive --background --stdin --set-home"), Assignments: true),
        new("time", null, OptionSet.Strict(string.Empty, "-p -v")),
        new("nice", null, OptionSet.Strict("-n --adjustment", string.Empty)),
        new("nohup", null, OptionSet.Strict(string.Empty, string.Empty)),
        new("timeout", null, OptionSet.Strict("-k --kill-after -s --signal", "--preserve-status --foreground -v --verbose"), SkipPositionals: 1),
        new("command", null, OptionSet.Strict(string.Empty, "-p -v -V")),
        new("exec", null, OptionSet.Strict("-a", "-c -l")),
        new("rtk", null, OptionSet.Strict(string.Empty, "-v -u --ultra-compact"), Words: "proxy err test summary"),
        new("xargs", null, OptionSet.Strict("-I -n -L -P -s -d -a -E --max-args --max-procs --delimiter --arg-file --replace --max-lines --max-chars --eof", "-0 -r -t -p -x -i -l --null --no-run-if-empty --verbose --interactive"), ExtraDynamic: true),
        new("npx", null, OptionSet.Strict("-p --package --node-options --registry --cache --userconfig --prefix --shell", "-y --yes -n --no --no-install -q --quiet --ignore-existing"), Package: true),
        new("bun", "x", OptionSet.Strict("-p --package", "--bun -b"), Package: true),
        new("bunx", null, OptionSet.Strict("-p --package", "--bun -b"), Package: true),
        new("pnpm", "dlx", OptionSet.Strict("--package -p", string.Empty), Package: true),
        new("pnpm", Binary, OptionSet.Strict(string.Empty, string.Empty)),
        new("pnpm", "exec", OptionSet.Strict("-C --dir --filter -F", "-r --recursive --if-present --shell-mode -c")),
        new("yarn", "dlx", OptionSet.Strict("-p --package", "-q --quiet"), Package: true),
        new("yarn", "exec", OptionSet.Strict(string.Empty, string.Empty)),
        new("yarn", "run", OptionSet.Strict(string.Empty, string.Empty)),
        new("yarn", Binary, OptionSet.Strict(string.Empty, string.Empty)),
        new("npm", "x", OptionSet.Strict("--package -p -w --workspace", "-y --yes --no --if-present --include-workspace-root"), Package: true),
        new("npm", "exec", OptionSet.Strict("--package -p -w --workspace", "-y --yes --no --if-present --include-workspace-root"), Package: true),
    ];

    private const string Binary = "*";

    private static readonly HashSet<string> PnpmCommands = new(
        ("add install i update up upgrade remove rm uninstall link ln unlink import install-test it rebuild rb prune fetch list ls ll why outdated audit licenses root bin store config c get set init create dlx exec run test t start publish pack deploy patch patch-commit env setup self-update completion doctor server recursive").Split(' '));

    private static readonly HashSet<string> YarnCommands = new(
        ("add bin cache config constraints dedupe dlx exec explain info init install link node npm patch plugin rebuild remove run search set stage unlink unplug up upgrade upgrade-interactive version why workspace workspaces").Split(' '));


    public static PrefixProgram? Find(string name, IReadOnlyList<ShellWord> args) =>
        All.FirstOrDefault(p => p.Name == name && (p.Sub is null || args.Count > 0 && (p.Sub == Binary ? !args[0].Text.StartsWith('-') && !(p.Name == "pnpm" ? PnpmCommands : YarnCommands).Contains(args[0].Text) : args[0].Text == p.Sub)));
}
