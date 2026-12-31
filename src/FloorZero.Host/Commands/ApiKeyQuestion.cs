using FloorZero.Engine.Accounts;

namespace FloorZero.Host.Commands;

// NewKey null keeps what is stored
internal sealed record ApiKeyAnswer(string? NewKey, bool MayHaveOne);

internal static class ApiKeyQuestion
{
    public static ApiKeyAnswer Ask(Prompter prompter, ApiKeyStore store)
    {
        prompter.Say($"API-Schlüssel (optional, {Prompter.Remove} entfernt): nur für den Abschlusslauf, wenn das Konto voll ist, höchstens 5 Dollar je Lauf.");
        var isSet = IsSet(prompter, store);
        var answer = prompter.AskSecret("API-Schlüssel", isSet is true)?.Trim();
        return new ApiKeyAnswer(string.IsNullOrEmpty(answer) ? null : answer, isSet is not false);
    }

    // Returns what happened, never the key
    public static string Store(ApiKeyStore store, ApiKeyAnswer answer)
    {
        switch (answer.NewKey)
        {
            case null:
                return answer.MayHaveOne ? "API-Schlüssel behalten." : "Kein API-Schlüssel gespeichert.";
            case Prompter.Remove:
                store.Remove();
                return "API-Schlüssel entfernt.";
            default:
                store.Save(answer.NewKey);
                return "API-Schlüssel gespeichert.";
        }
    }

    // Null when the stored key cannot be read
    private static bool? IsSet(Prompter prompter, ApiKeyStore store)
    {
        try
        {
            return StoreAccess.Read(store.Read) is not null;
        }
        catch (HostException)
        {
            prompter.Say($"Der gespeicherte API-Schlüssel ist nicht lesbar. Bitte neu eingeben oder mit {Prompter.Remove} entfernen.");
            return null;
        }
    }
}
