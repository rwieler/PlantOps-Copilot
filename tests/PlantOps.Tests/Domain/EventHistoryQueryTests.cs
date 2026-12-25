using PlantOps.Domain;

namespace PlantOps.Tests.Domain;

public class EventHistoryQueryTests
{
    private static readonly EquipmentId Id = EquipmentId.Parse("FILLER-03");
    private static readonly DateTimeOffset From = new(2026, 1, 15, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Times_are_converted_to_utc()
    {
        var local = new DateTimeOffset(2026, 1, 15, 6, 0, 0, TimeSpan.FromHours(-3));

        var query = new EventHistoryQuery(Id, local, local.AddHours(1));

        Assert.Equal(TimeSpan.Zero, query.From.Offset);
        Assert.Equal(9, query.From.Hour);
        Assert.Equal(10, query.To.Hour);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-60)]
    public void Empty_or_inverted_interval_is_rejected(int minutes) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new EventHistoryQuery(Id, From, From.AddMinutes(minutes)));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(EventHistoryQuery.MaxLimit + 1)]
    public void Limit_out_of_range_is_rejected(int limit) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new EventHistoryQuery(Id, From, From.AddHours(1), limit));
}
