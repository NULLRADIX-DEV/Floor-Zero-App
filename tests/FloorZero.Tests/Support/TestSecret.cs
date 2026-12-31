using System.Security.Cryptography;

namespace FloorZero.Tests.Support;

public static class TestSecret
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    public static string GitHubToken() => "gh" + "p_" + RandomNumberGenerator.GetString(Alphabet, 36);
}
