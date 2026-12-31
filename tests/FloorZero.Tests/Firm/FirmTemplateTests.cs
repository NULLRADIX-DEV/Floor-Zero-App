using FloorZero.Core.Firm;

namespace FloorZero.Tests.Firm;

public sealed class FirmTemplateTests
{
    [Fact]
    public void Template_has_eight_people_with_unique_roles()
    {
        Assert.Equal(8, FirmTemplate.People.Count);
        Assert.Distinct(FirmTemplate.People.Select(person => person.Role));
        Assert.Distinct(FirmTemplate.People.Select(person => person.Name));
    }

    [Fact]
    public void Only_known_model_names() =>
        Assert.All(FirmTemplate.People, person => Assert.Contains(person.Model, new[] { "opus", "sonnet", "haiku" }));
}
