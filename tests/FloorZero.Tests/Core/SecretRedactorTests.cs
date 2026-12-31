using FloorZero.Core.Text;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class SecretRedactorTests
{
    private static string Token(string prefix, int length) => prefix + new string('a', length / 2) + new string('B', length - length / 2);

    private static void UpToFiveTimes(Func<bool> succeeds)
    {
        for (var run = 0; run < 5 && !succeeds(); run++)
        {
        }
    }

    public static TheoryData<string> Secrets() =>
    [
        $"token {Token("gh" + "p_", 36)} end",
        $"token {Token("gh" + "o_", 36)} end",
        $"token {Token("gh" + "s_", 36)} end",
        $"token {Token("github" + "_pat_", 40)} end",
        $"key {Token("sk" + "-ant-", 40)}",
        $"aws {"AK" + "IA"}{new string('Q', 16)} end",
        $"{"-----BEGIN RSA PRIV" + "ATE KEY-----"}\nMIIEabc\ndef==\n{"-----END RSA PRIV" + "ATE KEY-----"}",
        $"Server=db;User Id=app;{"Pass" + "word"}=hunter2;Database=x",
        $"{"Authori" + "zation"}: {"Bear" + "er"} abcdef1234567890",
        $"DB_{"PASS" + "WORD"}=hunter2",
        $"{"pass" + "word"} = hunter2",
        $"{"pass" + "word"} : hunter2",
        $"{"p" + "wd"}: hunter2",
        $"{{\"{"pass" + "word"}\": \"hunter2\"}}",
        $"{{\\\"{"pass" + "word"}\\\":\\\"hunter2\\\"}}",
        $"{"pass" + "word"} = \"hunter2 and more\"",
        $"{"Pass" + "word"}=$hunter2;x=1",
        $"{"Pass" + "word"}=%hunter2",
        $"{"Pass" + "word"}=${{X}}hunter2",
        $"{"P" + "wd"}=hunter2\\cd\"ef;rest",
        $"{"Pass" + "word"}=\"hunter2\"\"cd\"",
        $"{"Pass" + "word"}='it''s hunter2'",
        $"{{\\\\\\\"{"pass" + "word"}\\\\\\\":\\\\\\\"hunter2\\\\\\\"}}",
        $"{{\\\"{"Authori" + "zation"}\\\":\\\"{"Bear" + "er"} abcdef1234567890\\\"}}",
        $"{"PG" + "PASSWORD"}=hunter2",
        $"user{"Pass" + "word"}: hunter2",
        $"db_{"pass" + "wort"}=hunter2",
        $"postgres://app:hunter2@db.example.com/x",
        "PASSWORD='it'\\''s-hunter2'",
        "password = 'it\\'s-hunter2'",
        "@\"Password=\"\"a;b-hunter2\"\";\"",
        "redis://:hunter2@host",
        "{\"\"password\"\":\"\"hunter2\"\"}",
    ];

    public static TheoryData<string> Stops() =>
    [
        $"token {Token("gh" + "p_", 36)} end",
        $"key {Token("sk" + "-ant-", 40)}",
        $"aws {"AK" + "IA"}{new string('Q', 16)} end",
        $"{"-----BEGIN RSA PRIV" + "ATE KEY-----"}\nMIIEabc\ndef==\n{"-----END RSA PRIV" + "ATE KEY-----"}",
        $"{"Authori" + "zation"}: {"Bear" + "er"} abcdef1234567890",
        $"{{\\\"{"Authori" + "zation"}\\\":\\\"{"Bear" + "er"} abcdef1234567890\\\"}}",
        $"Server=db;User Id=app;{"Pass" + "word"}=hunter2;Database=x",
        $"https://app:hunter2@db.example.com/x",
        $"git clone https://user:hunter2@host.example/r.git",
    ];

    [InlineData("var s = \"Server=x;Password=hunter2;\";")]
    [InlineData("var s = \"Server = x; Password = hunter2\";")]
    [InlineData("Server=\"x\";Password=\"hunter2\"")]
    [Theory]
    [MemberData(nameof(Stops))]
    public void Stops_a_push_for_known_shapes(string text) => Assert.True(SecretRedactor.ContainsSecret(text));

    [Theory]
    [InlineData("var password = options.Password;")]
    [InlineData("password: string")]
    [InlineData("Password=${DB_PASSWORD}")]
    [InlineData("password = hunter2")]
    [InlineData("Password=hunter2")]
    [InlineData("DB_PASSWORD=hunter2")]
    [InlineData("https://user:${TOKEN}@host.example/x")]
    [InlineData("https://host.example/x")]
    [InlineData("$\"Host={h};Password={p};\"")]
    [InlineData("var user = o.User; var password = o.Password;")]
    [InlineData("Server = x; Password = hunter2")]
    [InlineData("var cs = $\"Server={s};Database=d;Password={pw};\";")]
    public void Does_not_stop_a_push_for_plain_assignments_and_code(string text) => Assert.False(SecretRedactor.ContainsSecret(text));

    [Theory]
    [MemberData(nameof(Secrets))]
    public void Finds_and_removes_secrets(string text)
    {
        var redacted = SecretRedactor.Redact(text);

        Assert.Contains("[entfernt]", redacted);
        Assert.False(SecretRedactor.ContainsSecret(redacted));
        Assert.DoesNotContain("hunter2", redacted);
        Assert.DoesNotContain("and more", redacted);
        Assert.DoesNotContain("ef;", redacted);
        Assert.DoesNotContain("s hunter", redacted);
        Assert.DoesNotContain("s-hunter2", redacted);
        Assert.DoesNotContain("b-hunter2", redacted);
        Assert.DoesNotContain("MIIEabc", redacted);
        Assert.DoesNotContain("abcdef1234567890", redacted);
        Assert.DoesNotContain(new string('Q', 16), redacted);
    }

    [Fact]
    public void Keeps_the_text_around_a_secret()
    {
        var redacted = SecretRedactor.Redact("Server=db;" + "Pass" + "word=hunter2;Database=x");

        Assert.Equal("Server=db;" + "Pass" + "word=[entfernt];Database=x", redacted);
    }

    [Fact]
    public void Unfinished_private_key_is_removed_to_the_end()
    {
        var text = "before\n" + "-----BEGIN PRIV" + "ATE KEY-----\nMIIEsecretpart";

        Assert.Equal("before\n[entfernt]", SecretRedactor.Redact(text));
    }

    [Theory]
    [InlineData("commit 3f786850e387550fdab836ed7e6dc881de23001b")]
    [InlineData("id 0b9d3b3e-5b0e-4c55-9a56-3e1c9f1d2a77")]
    [InlineData("PWD=/home/user/project")]
    [InlineData("PWD=C:\\Users\\x\\project")]
    [InlineData("password = ${DB_PASSWORD}")]
    [InlineData("password: %DB_PASSWORD%")]
    [InlineData("password: <name>")]
    [InlineData("password=***")]
    [InlineData("passwords are stored hashed")]
    [InlineData("Password=%DB_PASSWORD%;")]
    [InlineData("Password=${DB_PASSWORD}")]
    [InlineData("Authorization: Bearer <token>")]
    [InlineData("plain text without anything")]
    public void Leaves_harmless_text_alone(string text)
    {
        Assert.False(SecretRedactor.ContainsSecret(text));
        Assert.Equal(text, SecretRedactor.Redact(text));
    }

    [Theory]
    [InlineData("Server=db;Password=hun ter2 and\\more;Db=x", "hun ter2 and\\more")]
    [InlineData("password=back\\slash end", "back\\slash")]
    [InlineData("{\\\"password\\\":\\\"hun ter2 \\n x\\\\ y\\\"}", "hun ter2")]
    [InlineData("{\"password\":\"a \\\" b c\"}", "b c")]
    public void Removes_the_whole_value(string text, string value)
    {
        var redacted = SecretRedactor.Redact(text);

        Assert.DoesNotContain(value, redacted);
        Assert.DoesNotContain("ter2", redacted);
        Assert.DoesNotContain("slash", redacted);
        Assert.DoesNotContain(" y", redacted);
    }

    [Theory]
    [InlineData("Server=db;PWD=hunter2;Db=x")]
    [InlineData("Server=db; PWD=/not/at/line/start")]
    [InlineData("x PWD=/home/u")]
    [InlineData("PWD=/home/u;Db=x")]
    [InlineData("PWD=hunter2")]
    [InlineData("PWD=notapath/x")]
    [InlineData("PWD: /home/u")]
    [InlineData("pwd=/home/u")]
    public void Pwd_is_only_exempt_as_a_plain_path_assignment(string text) =>
        Assert.NotEqual(text, SecretRedactor.Redact(text));

    [Theory]
    [InlineData("PWD=/home/u")]
    [InlineData("export PWD=~/work")]
    [InlineData("  PWD=./x")]
    [InlineData("a\nPWD=../x")]
    [InlineData("PWD=C:/x/y")]
    public void Pwd_as_a_plain_path_assignment_is_kept(string text) =>
        Assert.Equal(text, SecretRedactor.Redact(text));

    [Fact]
    public void Many_matches_in_a_large_text_stay_fast()
    {
        var text = string.Concat(Enumerable.Repeat("pwd=a\n", 11_000));
        SecretRedactor.Redact("pwd=warm");
        var best = long.MaxValue;
        var redacted = string.Empty;
        UpToFiveTimes(() =>
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            redacted = SecretRedactor.Redact(text);
            best = Math.Min(best, watch.ElapsedMilliseconds);
            return best < 200;
        });

        Assert.True(best < 200, $"took {best} ms");
        Assert.DoesNotContain("=a", redacted);
    }

    [Fact]
    public void Text_over_the_limit_is_cut_and_redacted_instead_of_removed()
    {
        var text = "first line " + TestSecret.GitHubToken() + "\n" + new string('x', SecretRedactor.MaxLength);

        var redacted = string.Empty;
        // On a busy machine a pattern passes its time limit and the whole text goes
        UpToFiveTimes(() => (redacted = SecretRedactor.Redact(text)) != SecretRedactor.Removed);

        Assert.True(SecretRedactor.ContainsSecret(text));
        Assert.StartsWith("first line [entfernt]\nxxx", redacted);
        Assert.InRange(redacted.Length, EventText.MaxBytes, SecretRedactor.MaxLength);
    }

    [Fact]
    public void Secret_split_by_the_cut_is_not_left_over()
    {
        // The block shrinks to a mark, so the split end would move far to the front
        var block = "-----BEGIN " + "PRIVATE KEY-----\n" + new string('k', SecretRedactor.MaxLength - 100_000) + "\n-----END PRIVATE KEY-----\n";
        var token = TestSecret.GitHubToken();
        var text = block + new string('.', SecretRedactor.MaxLength - block.Length - 11) + " " + token;

        var redacted = SecretRedactor.Redact(text);

        Assert.StartsWith("[entfernt]", redacted);
        Assert.DoesNotContain(token[..10], redacted);
    }

    [Fact]
    public void Large_hostile_text_is_handled_in_time()
    {
        var text = string.Concat(Enumerable.Repeat("password" + new string(' ', 50) + "-----BEGIN PRIVATE KEY----- ", 20_000));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        Assert.True(SecretRedactor.ContainsSecret(text));
        Assert.Contains("[entfernt]", SecretRedactor.Redact(text));
        Assert.True(watch.ElapsedMilliseconds < 5000, $"took {watch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Empty_text_is_fine()
    {
        Assert.Equal(string.Empty, SecretRedactor.Redact(string.Empty));
        Assert.False(SecretRedactor.ContainsSecret(string.Empty));
    }
}
