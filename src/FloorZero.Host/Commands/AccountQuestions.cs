using FloorZero.Core;
using FloorZero.Engine.Accounts;

namespace FloorZero.Host.Commands;

internal static class AccountQuestions
{
    public static ClaudeAccount Ask(Prompter prompter, ClaudeAccount? old)
    {
        prompter.Say("Claude-Konto. In seinem Config-Ordner liegt die Anmeldung. Ist sein Limit voll, pausiert die Arbeit, bis es wieder frei ist.");
        var name = prompter.Ask("Name des Claude-Kontos", old?.Name, value =>
            value.Length == 0 || value == Prompter.Remove ? "Bitte einen Namen eingeben." : null);
        var folder = prompter.Ask("Config-Ordner", old?.ConfigDirectory ?? DefaultFolder(name), value =>
            Path.IsPathFullyQualified(value) ? null : "Bitte einen vollständigen Pfad angeben.");
        var account = old ?? new ClaudeAccount(Guid.CreateVersion7(), name, folder);
        return account with { Name = name, ConfigDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) };
    }

    private static string? DefaultFolder(string name) =>
        name is "." or ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            ? null
            : Path.Combine(FloorZeroPaths.Accounts, name);
}
