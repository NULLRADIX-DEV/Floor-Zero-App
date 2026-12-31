namespace FloorZero.Core.Guarding;

internal static class SafetyNet
{
    public static bool HitsFolder(IReadOnlyList<string> texts, IEnumerable<string> folders, string? workFolder = null)
    {
        var variants = folders.Where(f => !string.IsNullOrWhiteSpace(f)).SelectMany(Spellings).ToList();
        var own = string.IsNullOrWhiteSpace(workFolder) ? [] : Spellings(workFolder).ToList();
        return texts.SelectMany(Decoded).Any(text => variants.Any(variant => Places(text, variant).Any(at => !GoesOnInto(text, at, variant, own))));
    }

    public static bool HitsHost(IReadOnlyList<string> texts, IEnumerable<string> blockedHosts)
    {
        var blocked = blockedHosts.Where(h => !string.IsNullOrWhiteSpace(h)).ToList();
        var decoded = texts.SelectMany(Decoded).ToList();
        return decoded.Where(HostName.TooManyColons).Any(t => blocked.Any(b => t.Contains(b.Trim().TrimStart('*').TrimStart('.'), StringComparison.OrdinalIgnoreCase)))
               || decoded.SelectMany(t => HostName.Candidates(t, bare: false)).OfType<string>().Any(host => blocked.Any(b => HostName.Matches(host, b)));
    }

    private static IEnumerable<string> Decoded(string text)
    {
        yield return text;
        if (text.Contains('%')) yield return Uri.UnescapeDataString(text);
    }

    private static IEnumerable<string> Spellings(string folder)
    {
        var full = GuardPath.Normalize(folder).TrimEnd('\\', '/');
        yield return full;
        yield return full.Replace('\\', '/');
        if (!OperatingSystem.IsWindows() || full.Length < 3 || full[1] != ':') yield break;
        var rest = full[2..].Replace('\\', '/');
        var drive = char.ToLowerInvariant(full[0]);
        yield return $"/{drive}{rest}";
        yield return $"/cygdrive/{drive}{rest}";
        yield return $"/mnt/{drive}{rest}";
    }

    private static IEnumerable<int> Places(string text, string variant)
    {
        var start = 0;
        while (start <= text.Length - variant.Length)
        {
            var at = text.IndexOf(variant, start, FolderPath.Comparison);
            if (at < 0) yield break;
            var end = at + variant.Length;
            if (end == text.Length || !(char.IsLetterOrDigit(text[end]) || text[end] is '_' or '-' or '.')) yield return at;
            start = at + 1;
        }
    }

    private static bool EndsAt(string text, int at, string work)
    {
        if (!text.AsSpan(at).StartsWith(work, FolderPath.Comparison)) return false;
        var end = at + work.Length;
        return end == text.Length || char.IsWhiteSpace(text[end]) || "/\\\"'`);:".Contains(text[end]);
    }

    // A folder above the work folder is not meant where the text goes on into it
    private static bool GoesOnInto(string text, int at, string variant, List<string> own) =>
        own.Any(work => work.Length > variant.Length && work[variant.Length] is '/' or '\\'
                        && EndsAt(text, at, work) && !text.AsSpan(at + work.Length).Contains("..", StringComparison.Ordinal));
}
