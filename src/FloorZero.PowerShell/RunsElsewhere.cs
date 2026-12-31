using FloorZero.Core.Guarding;

namespace FloorZero.PowerShell;

// Programs that carry a command to another machine or into a container, its kind would allow any command there
internal static class RunsElsewhere
{
    private static readonly HashSet<string> Always =
        ["ssh", "plink", "sftp", "telnet", "psexec", "psexec64", "paexec", "winrs", "az", "aws", "gcloud", "lxc-attach"];

    private static readonly HashSet<string> Shells = ["sh", "bash", "dash", "zsh", "ash", "ksh", "fish", "cmd", "powershell", "pwsh"];

    public static string Place(string program) => program switch
    {
        "docker" or "podman" or "nerdctl" or "docker-compose" or "podman-compose" => "in einem Container",
        "az" or "aws" or "gcloud" => "bei einem Cloud-Anbieter",
        _ => "auf einem anderen Rechner",
    };

    public static bool Is(string program, IReadOnlyList<ShellWord> words) => program switch
    {
        "docker" or "podman" or "nerdctl" or "docker-compose" or "podman-compose" => IntoContainer(words),
        "kubectl" or "oc" => First(words) is "exec" or "run" or "attach" or "debug",
        "vagrant" => First(words) is "ssh" or "winrm",
        "multipass" => First(words) is "exec" or "shell",
        "lxc" => First(words) is "exec",
        "gh" => First(words) is "codespace" && words.Count > 1 && words[1].Text == "ssh",
        _ => Always.Contains(program),
    };

    private static string? First(IReadOnlyList<ShellWord> words) => words.Count > 0 ? words[0].Text.ToLowerInvariant() : null;

    private static bool IntoContainer(IReadOnlyList<ShellWord> words)
    {
        var rest = OptionReader.Read(words, DockerCommand.Global, leadingOnly: true).Rest.Select(word => word.Text.ToLowerInvariant()).ToList();
        var verb = rest.FirstOrDefault() is "compose" or "container" ? rest.ElementAtOrDefault(1) : rest.FirstOrDefault();
        return verb == "exec" || verb is "run" or "create" && rest.Any(IsShell);
    }

    // Also behind an option as in --entrypoint=/bin/sh
    private static bool IsShell(string word) => Shells.Contains(ProgramName.Of(word[(word.LastIndexOf('=') + 1)..]));
}
