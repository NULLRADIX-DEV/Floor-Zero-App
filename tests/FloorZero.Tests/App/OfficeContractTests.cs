using System.Text.Json;
using FloorZero.Host.App;
using FloorZero.Host.App.Contracts;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.App;

public sealed class OfficeContractTests
{
    [Fact]
    public void Office_sections_are_part_of_the_contract()
    {
        object[] expected =
        [
            new SectionShape<FigureView>("figures"),
            new SectionShape<OfficeSettings>("office"),
            new FlowShape<MomentView>("moments"),
            new CallShape<SaveFigureRequest, Done>("figures.save"),
            new CallShape<SaveOfficeRequest, Done>("office.save"),
        ];

        Assert.All(expected, shape => Assert.Contains(shape, ContractTypes.Shapes));
    }

    [Fact]
    public void Missing_look_is_written_as_null() => Assert.Equal(
        """{"id":"ceo","partnerId":null,"look":null}""",
        JsonSerializer.Serialize(new FigureView("ceo", null, null), AppJson.Options));

    [Fact]
    public void Null_look_can_be_saved() => Assert.Equal(
        new SaveFigureRequest("ceo", null),
        JsonSerializer.Deserialize<SaveFigureRequest>("""{"id":"ceo","look":null}""", AppJson.Options));
}
