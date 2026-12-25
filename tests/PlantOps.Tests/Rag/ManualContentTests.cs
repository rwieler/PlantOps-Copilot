using System.Globalization;
using System.Text.RegularExpressions;
using PlantOps.Domain;
using PlantOps.Rag;
using PlantOps.Simulator;

namespace PlantOps.Tests.Rag;

/// <summary>The manuals and the simulator are written separately; these tests keep them consistent.</summary>
public partial class ManualContentTests
{
    private static readonly IReadOnlyList<ManualChunk> Chunks =
        ManualChunker.LoadDirectory(Path.Combine(AppContext.BaseDirectory, "manuals"));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void There_are_eight_manuals() => Assert.Equal(8, Chunks.Select(c => c.Document).Distinct().Count());

    [Fact]
    public async Task Every_simulated_alarm_has_its_own_section()
    {
        foreach (var scenario in ScenarioCatalog.All)
        {
            foreach (var alarm in await new SimulatedEquipmentDataSource(scenario).GetActiveAlarmsAsync(cancellationToken: Token))
            {
                Assert.Contains(Chunks, c => c.Section.StartsWith(alarm.Code, StringComparison.Ordinal)
                    && c.Title.StartsWith(alarm.EquipmentId.Value, StringComparison.Ordinal));
            }
        }
    }

    [Fact]
    public async Task Healthy_readings_are_inside_the_documented_ranges()
    {
        // At the start of the shift no scenario has drifted yet.
        foreach (var scenario in ScenarioCatalog.All)
        {
            var source = new SimulatedEquipmentDataSource(scenario);
            foreach (var equipment in await source.ListEquipmentAsync(Token))
            {
                var table = Chunks.Single(c => c.Section == "Normal operating values"
                    && c.Title.StartsWith(equipment.Id.Value, StringComparison.Ordinal)).Text;
                var history = await source.GetEventHistoryAsync(
                    new(equipment.Id, PlantClock.ShiftStart, PlantClock.ShiftStart.AddMinutes(1)), Token);
                var measurement = history!.Events.Single(e => e.Type == EquipmentEventType.Measurement).Message;
                foreach (Match reading in Reading().Matches(measurement))
                {
                    var range = Regex.Match(table, $@"\| {reading.Groups["name"].Value} \| (?<min>\S+) to (?<max>\S+) (?<unit>\S+) \|");
                    Assert.True(range.Success, $"{equipment.Id} {reading.Groups["name"].Value} is not documented.");
                    Assert.Equal(reading.Groups["unit"].Value, range.Groups["unit"].Value);
                    Assert.InRange(Number(reading, "value"), Number(range, "min"), Number(range, "max"));
                }
            }
        }
    }

    private static double Number(Match match, string group) =>
        double.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"(?<name>\w+)=(?<value>\S+) (?<unit>[^;]+)")]
    private static partial Regex Reading();
}
