using System.Text.RegularExpressions;

namespace FloorZero.Core.Repos;

public static partial class UserInfo
{
    public static string Strip(string text) => LeadingPattern().Replace(UrlPattern().Replace(text, ""), "");

    [GeneratedRegex(@"(?<=://)\S*@")]
    private static partial Regex UrlPattern();

    [GeneratedRegex(@"^\S*@")]
    private static partial Regex LeadingPattern();
}
