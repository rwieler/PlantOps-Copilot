using PlantOps.Domain;

namespace PlantOps.Tests.Domain;

public class EquipmentIdTests
{
    [Theory]
    [InlineData("FILLER-03")]
    [InlineData("filler-03")]
    [InlineData("  Filler-03 ")]
    public void Valid_input_is_normalized(string input)
    {
        Assert.True(EquipmentId.TryParse(input, out var id));
        Assert.Equal("FILLER-03", id.Value);
        Assert.Equal(EquipmentId.Parse("FILLER-03"), id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("FILLER")]
    [InlineData("FILLER-3")]
    [InlineData("FILLER-003")]
    [InlineData("FILLER-٠٣")] // Arabic-Indic digits
    [InlineData("FILLER-03; DROP TABLE alarms")]
    [InlineData("../FILLER-03")]
    [InlineData("A\nFILLER-03")]
    public void Invalid_input_is_rejected(string? input)
    {
        Assert.False(EquipmentId.TryParse(input, out var id));
        Assert.Null(id);
    }

    [Fact]
    public void Parse_throws_on_invalid_input() =>
        Assert.Throws<FormatException>(() => EquipmentId.Parse("nope"));
}
