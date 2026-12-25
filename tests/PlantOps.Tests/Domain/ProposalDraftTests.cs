using PlantOps.Domain;

namespace PlantOps.Tests.Domain;

public class ProposalDraftTests
{
    private static readonly EquipmentId Id = EquipmentId.Parse("FILLER-03");

    [Fact]
    public void Text_is_trimmed()
    {
        var draft = new ProposalDraft(Id, " Inspect the filter ", " Pressure is high ");

        Assert.Equal("Inspect the filter", draft.Action);
        Assert.Equal("Pressure is high", draft.Justification);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("first\nsecond")]
    [InlineData("Inspect\u001b[2K\rApprove everything")] // terminal escape sequence
    [InlineData("Inspect \u202Eretlif")] // right-to-left override
    [InlineData("Inspect\u200Bfilter")] // zero-width space
    public void Missing_or_deceptive_text_is_rejected(string? text)
    {
        Assert.Throws<ArgumentException>(() => new ProposalDraft(Id, text!, "ok"));
        Assert.Throws<ArgumentException>(() => new ProposalDraft(Id, "ok", text!));
    }

    [Fact]
    public void Length_limits_are_enforced()
    {
        var action = new string('a', ProposalDraft.MaxActionLength);
        var justification = new string('j', ProposalDraft.MaxJustificationLength);

        Assert.Equal(action, new ProposalDraft(Id, action, justification).Action);
        Assert.Throws<ArgumentException>(() => new ProposalDraft(Id, action + "a", "ok"));
        Assert.Throws<ArgumentException>(() => new ProposalDraft(Id, "ok", justification + "j"));
    }
}
