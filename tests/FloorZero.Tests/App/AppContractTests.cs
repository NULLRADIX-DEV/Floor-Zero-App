using System.Text.Json;
using FloorZero.Host.App;
using FloorZero.Host.App.Contracts;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.App;

public sealed class AppContractTests
{
    private static readonly string[] SecretWords = ["password", "secret", "key", "token"];

    private static readonly IReadOnlySet<Type> Shown = ContractTypes.Reachable([.. ContractTypes.Answers, .. ContractTypes.Items]);

    private static readonly IReadOnlySet<Type> All = ContractTypes.Reachable(
        [.. ContractTypes.Requests, .. ContractTypes.Answers, .. ContractTypes.Items, typeof(AppError)]);

    [Fact]
    public void Names_are_unique()
    {
        var names = ContractTypes.Shapes.Select(ContractTypes.NameOf).ToList();

        Assert.NotEmpty(names);
        Assert.Equal(names.Distinct(StringComparer.OrdinalIgnoreCase), names);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Every_contract_type_can_be_written_and_read(bool filled)
    {
        Assert.All(All.Where(type => !type.IsEnum), type =>
        {
            var written = JsonSerializer.Serialize(ContractTypes.Sample(type, filled), type, AppJson.Options);
            var read = JsonSerializer.Deserialize(written, type, AppJson.Options);

            Assert.Equal(written, JsonSerializer.Serialize(read, type, AppJson.Options));
            Assert.Equal(ContractTypes.Properties(type).Select(property => JsonNamingPolicy.CamelCase.ConvertName(property.Name)).Order(),
                NamesIn(written).Order());
        });
    }

    [Fact]
    public void Enums_are_written_as_words()
    {
        Assert.Equal("\"needsYou\"", JsonSerializer.Serialize(WorkState.NeedsYou, AppJson.Options));
        Assert.All(All.Where(type => type.IsEnum), type =>
        {
            foreach (var value in Enum.GetValues(type))
            {
                var written = JsonSerializer.Serialize(value, type, AppJson.Options);

                Assert.Equal($"\"{JsonNamingPolicy.CamelCase.ConvertName(value.ToString()!)}\"", written);
                Assert.Equal(value, JsonSerializer.Deserialize(written, type, AppJson.Options));
            }

            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("0", type, AppJson.Options));
        });
    }

    [Fact]
    public void Key_is_not_written()
    {
        var types = All.Where(type => type.IsAssignableTo(typeof(ILiveItem))).ToList();

        Assert.Equal(ContractTypes.Items.ToHashSet(), types.ToHashSet());
        Assert.All(types, type =>
        {
            var item = (ILiveItem)ContractTypes.Sample(type, filled: true);
            var written = JsonSerializer.SerializeToElement(new LiveChange("name", [item], []), AppJson.Options).GetProperty("items")[0];

            Assert.False(written.TryGetProperty("key", out _));
            Assert.Equal(item.Key, written.GetProperty("id").ToString());
        });
    }

    [Fact]
    public void No_contract_holds_a_secret()
    {
        Assert.Contains(typeof(DatabaseSettings), Shown);
        Assert.All(Shown.Where(type => !type.IsEnum).SelectMany(ContractTypes.Properties), property => Assert.False(
            property.PropertyType != typeof(bool) && SecretWords.Any(word => property.Name.Contains(word, StringComparison.OrdinalIgnoreCase)),
            $"{property.DeclaringType!.Name}.{property.Name}"));
    }

    [Theory]
    [InlineData("""{ "projectId": "0194a1b2-0000-7000-8000-000000000001", "paused": true, "other": 1 }""")]
    [InlineData("""{ "projectId": "0194a1b2-0000-7000-8000-000000000001" }""")]
    public void Request_with_other_properties_is_refused(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PauseProjectRequest>(json, AppJson.Options));

    [Fact]
    public void Null_for_a_required_text_is_refused() =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SetApiKeyRequest>("""{ "value": null }""", AppJson.Options));

    [Fact]
    public void Unconfirmed_words_differ_from_an_empty_list()
    {
        var read = JsonSerializer.Deserialize<ProjectSettings>(
            """{ "folders": [], "owners": [], "released": [], "blocked": [], "blockedWords": null }""", AppJson.Options)!;

        Assert.Null(read.BlockedWords);
    }

    [Fact]
    public void Settings_are_shown_without_the_company()
    {
        var settings = JsonSerializer.SerializeToNode(ContractTypes.Sample(typeof(SettingsView), filled: true), AppJson.Options)!;
        settings["company"] = null;

        Assert.Null(settings.Deserialize<SettingsView>(AppJson.Options)!.Company);
    }

    private static IEnumerable<string> NamesIn(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.EnumerateObject().Select(property => property.Name).ToList();
    }
}
