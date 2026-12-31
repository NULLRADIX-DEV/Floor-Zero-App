using System.Text.RegularExpressions;
using FloorZero.Core.Repos;
using FloorZero.Engine;

namespace FloorZero.Host.Commands;

internal static partial class SettingsQuestions
{
    private const string NoUserInfo = "Bitte ohne Benutzer und Passwort, zum Beispiel github.com/acme/tool.";

    public static HostSettings Ask(Prompter prompter, HostSettings? old, Guid companyId)
    {
        var settings = new HostSettings(
            new GitIdentity(
                prompter.AskRequired("Name für Commits", old?.Committer.Name),
                prompter.Ask("Mail für Commits", old?.Committer.Email, Mail)),
            DeviceName: prompter.AskRequired("Name dieses Geräts", old?.DeviceName ?? Environment.MachineName),
            AllowedOwners: prompter.AskList("Erlaubte GitHub-Besitzer", old?.AllowedOwners ?? [], Owner),
            ProjectFolders: prompter.AskList("Projektordner", old?.ProjectFolders ?? [], Folder),
            Released: prompter.AskList("Einzeln freigegebene Repos", old?.Released ?? [], text => Entry(text, block: false)),
            Blocked: prompter.AskList(
                "Gesperrt, auch bei erlaubtem Besitzer (Repo, Server oder Ordner)", old?.Blocked ?? [], text => Entry(text, block: true)),
            // Asked last
            Account: null!,
            DeviceId: old?.DeviceId ?? Guid.CreateVersion7(),
            CompanyId: companyId)
        {
            BlockedServers = Names(prompter, "Gesperrte MCP-Server (Teil des Namens)", old?.BlockedServers),
            PublishServers = Names(prompter, "Plattformen, auf denen nichts ohne Freigabe veröffentlicht wird (Teil des Servernamens)", old?.PublishServers),
            PublishPrograms = Names(prompter, "Programme, die dort veröffentlichen", old?.PublishPrograms),
        };
        return settings with { Account = AccountQuestions.Ask(prompter, old?.Account) };
    }

    private static IReadOnlyList<string> Names(Prompter prompter, string label, IReadOnlyList<string>? old) =>
        prompter.AskList(label, old ?? [], _ => null);

    private static string? Mail(string value) => value.Contains('@') ? null : "Bitte eine Mail-Adresse eingeben, zum Beispiel ada@example.org.";

    private static string? Owner(string value) =>
        OwnerPattern().IsMatch(value) ? null : "Bitte nur den Namen des Besitzers, zum Beispiel acme.";

    private static string? Folder(string value) =>
        IsSchemelessAddress(value) ? NoUserInfo
        : Path.IsPathFullyQualified(value) ? null
        : "Bitte einen vollständigen Pfad angeben.";

    private static string? Entry(string value, bool block)
    {
        var entry = RepoEntry.Parse(value, block);
        if (IsSchemelessAddress(value) || (entry?.Folder is null && value.Contains('@')))
        {
            return NoUserInfo;
        }

        return entry is null ? "Nicht lesbar. Bitte so schreiben: github.com/acme/tool oder als vollständiger Ordnerpfad." : null;
    }

    // //user@host/path counts as a rooted path
    private static bool IsSchemelessAddress(string value) => value.StartsWith("//", StringComparison.Ordinal) && value.Contains('@');

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9_-]*\z")]
    private static partial Regex OwnerPattern();
}
