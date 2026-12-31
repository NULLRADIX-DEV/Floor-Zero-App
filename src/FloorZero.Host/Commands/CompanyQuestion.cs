using System.Globalization;
using FloorZero.Data;

namespace FloorZero.Host.Commands;

internal static class CompanyQuestion
{
    // Devices on one database belong to one company
    public static Guid Ask(Prompter prompter, IReadOnlyList<Company> companies, Guid? old) => companies.Count switch
    {
        0 => old ?? Guid.CreateVersion7(),
        1 => companies[0].Id,
        _ => Choose(prompter, companies, old),
    };

    private static Guid Choose(Prompter prompter, IReadOnlyList<Company> companies, Guid? old)
    {
        prompter.Say("In der Datenbank stehen mehrere Firmen:");
        string? current = null;
        for (var index = 0; index < companies.Count; index++)
        {
            var number = (index + 1).ToString(CultureInfo.InvariantCulture);
            prompter.Say($"  {number}) {companies[index].Name} ({companies[index].Id})");
            current = companies[index].Id == old ? number : current;
        }

        var answer = prompter.Ask("Nummer der Firma", current, value =>
            TryNumber(value, companies.Count, out _) ? null : $"Bitte eine Zahl von 1 bis {companies.Count} eingeben.");
        TryNumber(answer, companies.Count, out var chosen);
        return companies[chosen - 1].Id;
    }

    private static bool TryNumber(string value, int count, out int number) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number >= 1 && number <= count;
}
