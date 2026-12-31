using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using FloorZero.Core.Repos;

namespace FloorZero.Engine;

public sealed record GitResult(int ExitCode, string Output, string Error)
{
    public IReadOnlyList<string> Lines =>
        [.. Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    public GitResult EnsureSuccess() => ExitCode == 0
        ? this
        : throw new InvalidOperationException($"git failed with exit code {ExitCode}: {UserInfo.Strip(Error.Trim())}");
}

public sealed class GitOutputTooLargeException() : Exception("git wrote more than allowed");

public static class Git
{
    private const string BatchSsh = "ssh -o BatchMode=yes";

    public static async Task<GitResult> RunAsync(string folder, IReadOnlyList<string> arguments, CancellationToken ct, bool contactsRemote = false, int? maxOutput = null,
        IReadOnlyDictionary<string, string>? variables = null, string? input = null) =>
        await StartAsync(folder, arguments, contactsRemote ? await SshCommandAsync(folder, arguments, variables, ct) : null, contactsRemote, maxOutput, variables, input, ct);

    private static async Task<string?> SshCommandAsync(string folder, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string>? variables, CancellationToken ct)
    {
        if (Environment.GetEnvironmentVariable("GIT_SSH_COMMAND") is { Length: > 0 } fromEnvironment)
        {
            return fromEnvironment + " -o BatchMode=yes";
        }

        if (Environment.GetEnvironmentVariable("GIT_SSH") is { Length: > 0 }
            || arguments.Any(argument => argument.StartsWith("core.sshCommand=", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var configured = await StartAsync(folder, ["config", "--get", "core.sshCommand"], null, false, null, variables, null, ct);
        return configured.ExitCode == 0 ? null : BatchSsh;
    }

    private static async Task<GitResult> StartAsync(string folder, IReadOnlyList<string> arguments, string? ssh, bool contactsRemote, int? maxOutput,
        IReadOnlyDictionary<string, string>? variables, string? input, CancellationToken ct)
    {
        if (arguments.Any(argument => argument.Contains('\0')))
        {
            throw new ArgumentException("A git argument must not contain a NUL character.", nameof(arguments));
        }

        var info = new ProcessStartInfo("git")
        {
            WorkingDirectory = folder,
            CreateNoWindow = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        // Like variables of the process, so the inherited ones are removed from them too
        foreach (var (name, value) in variables ?? ReadOnlyDictionary<string, string>.Empty)
        {
            info.Environment[name] = value;
        }

        PrepareEnvironment(info.Environment, ssh, contactsRemote);

        try
        {
            var result = await ProcessRun.RunAsync(info, input, ct, maxOutput);
            return new GitResult(result.ExitCode, result.Output, result.Error);
        }
        catch (OutputTooLargeException)
        {
            throw new GitOutputTooLargeException();
        }
    }

    private static void PrepareEnvironment(IDictionary<string, string?> environment, string? ssh, bool contactsRemote)
    {
        GitEnvironment.RemoveInherited(environment);
        environment["GIT_TERMINAL_PROMPT"] = "0";
        environment["GCM_INTERACTIVE"] = "never";
        environment["GIT_ASKPASS"] = "";
        environment["SSH_ASKPASS_REQUIRE"] = "never";
        environment["LANGUAGE"] = "en";
        environment["LC_MESSAGES"] = "C";
        if (!contactsRemote)
        {
            environment["GIT_NO_LAZY_FETCH"] = "1";
        }

        if (ssh is not null)
        {
            environment["GIT_SSH_COMMAND"] = ssh;
        }
    }

}
