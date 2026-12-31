using System.Text.Json;
using FloorZero.Core.Guarding;

namespace FloorZero.Tests.Core;

public sealed class CallHashTests
{
    private static readonly Guid Session = new("11111111-2222-3333-4444-555555555555");

    [Fact]
    public void Hash_is_sha256_in_lowercase_hex() => Assert.Matches("^[0-9a-f]{64}$", Hash("{}"));

    [Theory]
    [InlineData("""{"a":1,"b":{"c":2,"d":3}}""", """{ "b": { "d": 3, "c": 2 }, "a": 1 }""")]
    [InlineData("""{"a":"A"}""", "{\"a\":\"\\u0041\"}")]
    public void Same_input_gives_same_hash(string first, string second) => Assert.Equal(Hash(first), Hash(second));

    [Theory]
    [InlineData("""{"a":[1,2]}""", """{"a":[2,1]}""")]
    [InlineData("""{"a":1}""", """{"a":1.0}""")]
    [InlineData("""{"a":10}""", """{"a":1e1}""")]
    [InlineData("""{"a":1}""", """{"a":"1"}""")]
    [InlineData("""{"a":"x","b":"y"}""", """{"a":"y","b":"x"}""")]
    [InlineData("""{"ab":"c"}""", """{"a":"bc"}""")]
    [InlineData("""{"a":1,"a":2}""", """{"a":2,"a":1}""")]
    [InlineData("""{"a":true}""", """{"a":false}""")]
    [InlineData("""{"a":true}""", """{"a":null}""")]
    [InlineData("""{"a":"x"}""", """{"a":" x "}""")]
    [InlineData("""{"a":1}""", """{"A":1}""")]
    [InlineData("""{"a":"\u00e9"}""", """{"a":"e\u0301"}""")]
    public void Other_input_gives_other_hash(string first, string second) => Assert.NotEqual(Hash(first), Hash(second));

    [Fact]
    public void Session_tool_and_folder_are_part_of_the_hash()
    {
        var hashes = new[]
        {
            Hash("{}"),
            Hash("{}", session: Guid.Empty),
            Hash("{}", tool: "Write"),
            Hash("{}", folder: "/other"),
            Hash("{}", tool: "Bas", folder: "h/work"),
        };

        Assert.Equal(hashes.Length, hashes.Distinct().Count());
    }

    [Fact]
    public void Content_of_called_files_is_part_of_the_hash()
    {
        var hashes = new[]
        {
            Hash("{}"),
            Hash("{}", contents: ["a"]),
            Hash("{}", contents: ["b"]),
            Hash("{}", contents: ["a", "b"]),
            Hash("{}", contents: ["b", "a"]),
        };

        Assert.Equal(hashes.Length, hashes.Distinct().Count());
    }

    [Theory]
    [InlineData("Bash")]
    [InlineData("PowerShell")]
    public void Description_of_a_shell_call_does_not_count(string tool) =>
        Assert.Equal(Hash("""{"command":"ls","description":"List files"}""", tool: tool), Hash("""{"command":"ls","description":"Show the files"}""", tool: tool));

    [Theory]
    [InlineData("mcp__tracker__create", """{"description":"a"}""", """{"description":"b"}""")]
    [InlineData("Bash", """{"command":"ls","more":{"description":"a"}}""", """{"command":"ls","more":{"description":"b"}}""")]
    [InlineData("Bash", """{"command":"ls","timeout":1}""", """{"command":"ls","timeout":2}""")]
    public void Every_other_field_counts(string tool, string first, string second) =>
        Assert.NotEqual(Hash(first, tool: tool), Hash(second, tool: tool));

    private static string Hash(string input, Guid? session = null, string tool = "Bash", string folder = "/work", string[]? contents = null)
    {
        using var document = JsonDocument.Parse(input);
        return CallHash.Of(session ?? Session, tool, folder, document.RootElement, contents ?? []);
    }
}
