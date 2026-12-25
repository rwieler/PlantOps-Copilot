using System.Text.Json;
using PlantOps.Domain;
using PlantOps.Simulator;

namespace PlantOps.Tests.Simulator;

public class ScenarioTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static TheoryData<string> ScenarioIds => [.. ScenarioCatalog.All.Select(s => s.Id)];

    [Fact]
    public void Catalog_has_five_scenarios_with_distinct_ids_and_causes()
    {
        Assert.Equal(5, ScenarioCatalog.All.Count);
        Assert.Equal(5, ScenarioCatalog.All.Select(s => s.Id).Distinct().Count());
        Assert.Equal(5, ScenarioCatalog.All.Select(s => s.GroundTruth.CauseId).Distinct().Count());
    }

    [Fact]
    public void Unknown_scenario_is_not_found() => Assert.False(ScenarioCatalog.TryGet("nope", out _));

    [Theory]
    [MemberData(nameof(ScenarioIds))]
    public async Task Same_seed_gives_identical_data(string id) =>
        Assert.Equal(await DumpAsync(id, seed: 1), await DumpAsync(id, seed: 1));

    [Theory]
    [MemberData(nameof(ScenarioIds))]
    public async Task Different_seed_gives_different_data(string id) =>
        Assert.NotEqual(await DumpAsync(id, seed: 1), await DumpAsync(id, seed: 2));

    [Theory]
    [MemberData(nameof(ScenarioIds))]
    public async Task Exposed_data_does_not_reveal_the_cause(string id)
    {
        var dump = await DumpAsync(id);

        Assert.DoesNotContain(Get(id).GroundTruth.CauseId, dump, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Get(id).GroundTruth.Description, dump, StringComparison.OrdinalIgnoreCase);
        string[] causeWords = ["clog", "obstruct", "jam", "worn", "wear", "dirty", "contaminat", "cavitat"];
        Assert.All(causeWords, word => Assert.DoesNotContain(word, dump, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [MemberData(nameof(ScenarioIds))]
    public async Task Faulty_machine_has_an_active_alarm_and_all_events_are_in_the_past(string id)
    {
        var source = Create(id);

        var alarms = await source.GetActiveAlarmsAsync(cancellationToken: Token);
        Assert.Contains(alarms, a => a.EquipmentId == Get(id).GroundTruth.EquipmentId);

        foreach (var equipment in await source.ListEquipmentAsync(Token))
        {
            var history = await source.GetEventHistoryAsync(
                new(equipment.Id, DateTimeOffset.MinValue, DateTimeOffset.MaxValue), Token);
            Assert.NotNull(history);
            Assert.False(history.Truncated);
            Assert.All(history.Events, e => Assert.InRange(e.Timestamp, PlantClock.ShiftStart, PlantClock.Now.AddTicks(-1)));
        }
    }

    // Final values that let an investigator tell the causes apart.
    [Theory]
    [InlineData("filler-low-fill", "FILLER-03", "filter_differential_pressure", 1.3, 1.5)]
    [InlineData("filler-low-fill", "FILLER-03", "fill_volume", 482, 486)]
    [InlineData("filler-low-fill", "FILLER-03", "infeed_bottle_count", 37, 43)]
    [InlineData("filler-starved", "FILLER-03", "filter_differential_pressure", 0.27, 0.33)]
    [InlineData("filler-starved", "FILLER-03", "infeed_bottle_count", 0, 0)]
    [InlineData("filler-starved", "CONV-01", "motor_current", 8.7, 9.1)]
    [InlineData("filler-starved", "CONV-01", "belt_speed", 0, 0)]
    [InlineData("capper-torque", "CAPPER-04", "torque_deviation", 0.4, 0.44)]
    [InlineData("capper-torque", "CAPPER-04", "clutch_temperature", 67, 69)]
    [InlineData("labeler-offset", "LABELER-05", "sensor_signal_strength", 39, 43)]
    [InlineData("labeler-offset", "LABELER-05", "web_tension", 21.5, 22.5)]
    [InlineData("rinser-low-pressure", "RINSER-02", "pump_inlet_pressure", 0.05, 0.11)]
    [InlineData("rinser-low-pressure", "RINSER-02", "pump_vibration", 7.2, 7.6)]
    public async Task Final_readings_carry_the_evidence(string id, string equipment, string signal, double min, double max)
    {
        var status = await StatusAsync(id, equipment);

        Assert.InRange(Assert.Single(status.Readings, r => r.Name == signal).Value!.Value, min, max);
    }

    [Theory]
    [InlineData("filler-low-fill", "FILLER-03", EquipmentState.Faulted)]
    [InlineData("filler-low-fill", "CONV-01", EquipmentState.Blocked)]
    [InlineData("filler-low-fill", "CAPPER-04", EquipmentState.Starved)]
    [InlineData("filler-starved", "FILLER-03", EquipmentState.Starved)]
    [InlineData("filler-starved", "CONV-01", EquipmentState.Faulted)]
    [InlineData("filler-starved", "RINSER-02", EquipmentState.Blocked)]
    [InlineData("rinser-low-pressure", "RINSER-02", EquipmentState.Faulted)]
    [InlineData("rinser-low-pressure", "FILLER-03", EquipmentState.Starved)]
    [InlineData("capper-torque", "CAPPER-04", EquipmentState.Running)]
    [InlineData("labeler-offset", "LABELER-05", EquipmentState.Running)]
    public async Task A_stop_starves_downstream_and_blocks_upstream(string id, string equipment, EquipmentState expected) =>
        Assert.Equal(expected, (await StatusAsync(id, equipment)).State);

    [Theory]
    [MemberData(nameof(ScenarioIds))]
    public async Task Bottle_count_is_a_whole_number(string id)
    {
        var status = await StatusAsync(id, "FILLER-03");

        var count = Assert.Single(status.Readings, r => r.Name == "infeed_bottle_count").Value!.Value;
        Assert.True(double.IsInteger(count));
    }

    [Fact]
    public async Task Resolved_alarm_stays_in_history_but_is_not_active()
    {
        var source = Create("capper-torque");
        var history = await source.GetEventHistoryAsync(
            new(EquipmentId.Parse("PACKER-06"), PlantClock.ShiftStart, PlantClock.Now), Token);

        Assert.Contains(history!.Events, e => e is { AlarmCode: "PCK-105", Type: EquipmentEventType.AlarmCleared });
        Assert.DoesNotContain(
            await source.GetActiveAlarmsAsync(cancellationToken: Token), a => a.Code == "PCK-105");
    }

    private static Scenario Get(string id)
    {
        Assert.True(ScenarioCatalog.TryGet(id, out var scenario));
        return scenario;
    }

    private static SimulatedEquipmentDataSource Create(string id, int seed = SimulatedEquipmentDataSource.DefaultSeed) =>
        new(Get(id), seed);

    private static async Task<EquipmentStatus> StatusAsync(string id, string equipment)
    {
        var status = await Create(id).GetStatusAsync(EquipmentId.Parse(equipment), Token);
        Assert.NotNull(status);
        return status;
    }

    /// <summary>Everything a consumer of the data source can see, as text.</summary>
    private static async Task<string> DumpAsync(string id, int seed = SimulatedEquipmentDataSource.DefaultSeed)
    {
        var source = Create(id, seed);
        var parts = new List<object?> { await source.GetActiveAlarmsAsync(cancellationToken: Token) };
        foreach (var equipment in await source.ListEquipmentAsync(Token))
        {
            parts.Add(await source.GetStatusAsync(equipment.Id, Token));
            parts.Add(await source.GetEventHistoryAsync(new(equipment.Id, PlantClock.ShiftStart, PlantClock.Now), Token));
        }

        return JsonSerializer.Serialize(parts);
    }
}
