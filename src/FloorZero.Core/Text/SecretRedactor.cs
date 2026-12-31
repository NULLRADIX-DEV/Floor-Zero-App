using System.Text;
using System.Text.RegularExpressions;

namespace FloorZero.Core.Text;

public static partial class SecretRedactor
{
    public const string Removed = "[entfernt]";
    public const int MaxLength = 2_000_000;
    private const int CutOverlap = 4096;

    private static readonly Regex[] TokenPatterns =
    [
        Pattern(@"-----BEGIN (?:[A-Z0-9]+ )*PRIVATE KEY-----[\s\S]*?(?:-----END (?:[A-Z0-9]+ )*PRIVATE KEY-----|\z)"),
        Pattern(@"\bgh[pousr]_[A-Za-z0-9]{20,}"),
        Pattern(@"\bgithub_pat_[A-Za-z0-9_]{20,}"),
        Pattern(@"\bsk-ant-[A-Za-z0-9_-]{16,}"),
        Pattern(@"(?<![A-Za-z0-9])sk-[A-Za-z0-9_-]{32,}"),
        Pattern(@"\b(?:AKIA|ASIA)[0-9A-Z]{16}\b"),
        Pattern(@"\bxox[abprs]-[A-Za-z0-9-]{10,}"),
        Pattern(@"\b[sr]k_live_[A-Za-z0-9]{16,}"),
        Pattern(@"\bAIza[0-9A-Za-z_-]{35}"),
        Pattern(@"(?i)\bauthorization\\*[""']?\s*[:=]\s*\\*[""']?(?:bearer|basic|token)\s+(?<secret>[A-Za-z0-9._~+/=-]{8,})"),
    ];

    private static readonly int SecretGroup = PasswordAssignment().GroupNumberFromName("secret");

    private static readonly Regex UrlPassword = Pattern(@"\b[A-Za-z][A-Za-z0-9+.-]*://[^\s/:@""'<>]*:(?<secret>[^\s/@""'<>]+)@");

    public static bool ContainsSecret(string text)
    {
        if (text.Length > MaxLength) return true;
        try
        {
            return TokenPatterns.Any(pattern => pattern.IsMatch(text))
                   || text.Contains("://", StringComparison.Ordinal) && UrlPassword.Matches(text).Any(match => !IsPlaceholder(match.Groups["secret"].Value))
                   || PasswordAssignment().Matches(text).Any(match => !IsHarmless(text, match) && InConnectionText(text, match));
        }
        catch (RegexMatchTimeoutException)
        {
            return true;
        }
    }

    public static string Redact(string text)
    {
        try
        {
            return text.Length > MaxLength ? RedactStart(text) : RedactAll(text);
        }
        catch (RegexMatchTimeoutException)
        {
            return Removed;
        }
    }

    // The cut may split a secret that no pattern finds then, so the end of the rest goes as well
    private static string RedactStart(string text)
    {
        var result = RedactAll(text[..MaxLength]);
        var end = result.Length - CutOverlap;
        if (end <= 0) return Removed;
        return result[..(char.IsHighSurrogate(result[end - 1]) ? end - 1 : end)];
    }

    private static string RedactAll(string text)
    {
        var result = TokenPatterns.Aggregate(text, (current, pattern) => pattern.Replace(current, Replace));
        if (result.Contains("://", StringComparison.Ordinal)) result = UrlPassword.Replace(result, Replace);
        var builder = new StringBuilder(result.Length);
        var position = 0;
        foreach (var (start, end) in Assignments(result))
        {
            builder.Append(result, position, start - position).Append(Removed);
            position = end;
        }

        return builder.Append(result, position, result.Length - position).ToString();
    }

    private static IEnumerable<(int Start, int End)> Assignments(string text) =>
        PasswordAssignment().Matches(text)
            .Where(match => !IsHarmless(text, match))
            .Select(match => (match.Groups[SecretGroup].Index, match.Index + match.Length));

    private static bool InConnectionText(string text, Match match)
    {
        if (match.Groups["sep"].Value != "=") return false;
        var start = Math.Max(text.LastIndexOf('\n', match.Index) + 1, match.Index - 300);
        var lineEnd = text.IndexOf('\n', match.Index);
        var end = Math.Min(lineEnd < 0 ? text.Length : lineEnd, match.Index + match.Length + 300);
        var (wholeStart, wholeEnd) = (start, end);
        var quoted = false;
        for (var i = match.Index - 1; i >= start && !quoted; i--)
        {
            if (text[i] is not ('"' or '\'')) continue;
            var close = text.IndexOf(text[i], match.Index, end - match.Index);
            if (close < 0) break;
            start = i + 1;
            end = close;
            quoted = true;
        }

        return Pairs(text.AsSpan(start, end - start), quoted) >= 2 || quoted && Pairs(text.AsSpan(wholeStart, wholeEnd - wholeStart), false) >= 2;
    }

    private static int Pairs(ReadOnlySpan<char> line, bool quoted)
    {
        var pairs = 0;
        foreach (var range in line.Split(';'))
        {
            if (quoted ? line[range].Contains('=') : IsTightPair(line[range])) pairs++;
        }

        return pairs;
    }

    private static bool IsTightPair(ReadOnlySpan<char> part)
    {
        var equals = part.IndexOf('=');
        return equals > 0 && equals < part.Length - 1 && !char.IsWhiteSpace(part[equals - 1]) && !char.IsWhiteSpace(part[equals + 1]);
    }

    private static bool IsPlaceholder(string value) => value.Length == 0 || value[0] is '$' or '%' or '<' or '{' || value == Removed;

    private static bool IsHarmless(string text, Match match)
    {
        var secret = match.Groups[SecretGroup];
        if (!secret.Success || secret.Length == 0) return true;
        var first = text[secret.Index];
        if (first == '{' || first is '$' or '%' or '<' or '*' && Placeholder().IsMatch(secret.Value)) return true;
        if (first is not ('/' or '~' or '.') && !(secret.Length > 1 && char.IsAsciiLetter(first) && text[secret.Index + 1] == ':'))
            return secret.Length == Removed.Length && secret.Value == Removed;
        return match.Groups["key"].Value is "PWD" or "OLDPWD" && match.Groups["sep"].Value == "=" && !EndsWithSemicolon(text, secret)
               && PathValue().IsMatch(secret.Value) && StartsLine(text, match.Index);
    }

    private static bool EndsWithSemicolon(string text, Group secret) =>
        secret.Index + secret.Length < text.Length && text[secret.Index + secret.Length] == ';';

    private static bool StartsLine(string text, int index)
    {
        var start = index;
        while (start > 0 && text[start - 1] != '\n') start--;
        return Prefix().IsMatch(text.AsSpan(start, index - start));
    }

    private static Regex Pattern(string pattern) => new(pattern, RegexOptions.CultureInvariant | RegexOptions.Compiled, TimeSpan.FromMilliseconds(500));

    private static string Replace(Match match)
    {
        var secret = match.Groups["secret"];
        if (!secret.Success) return Removed;
        var start = secret.Index - match.Index;
        return match.Value[..start] + Removed + match.Value[(start + secret.Length)..];
    }

    [GeneratedRegex(
        @"(?<![A-Za-z0-9_])(?<key>(?i:[A-Za-z0-9_]*(?:password|passwort|passwd|pwd)))\\*[""']{0,2}[ \t]*(?<sep>[:=])[ \t]*(?:\\+""(?<secret>(?:(?!\\+"").)+)|""""(?<secret>(?:(?!"""").)+)""""[^\s;,]*|""(?<secret>(?:[^""\\\r\n]|\\.|"""")+)""[^\s;,]*|'(?<secret>(?:[^'\\\r\n]|\\.|'')+)'[^\s;,]*|(?<secret>[^;\r\n]+))",
        RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 500)]
    private static partial Regex PasswordAssignment();

    [GeneratedRegex(@"^(?:\$\{[A-Za-z0-9_]+\}|%[A-Za-z0-9_]+%|<[^<>\s]+>|\*{3,})$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 500)]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"^(?:/|~/|\./|\.\./|[A-Za-z]:[\\/])", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 500)]
    private static partial Regex PathValue();

    [GeneratedRegex(@"^[ \t]*(?:export[ \t]+)?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 500)]
    private static partial Regex Prefix();
}
