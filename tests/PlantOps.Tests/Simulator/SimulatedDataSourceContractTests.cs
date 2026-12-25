using PlantOps.Domain;
using PlantOps.Simulator;
using PlantOps.Tests.Contracts;

namespace PlantOps.Tests.Simulator;

public class SimulatedDataSourceContractTests : EquipmentDataSourceContractTests
{
    protected override EquipmentId KnownId => EquipmentId.Parse("FILLER-03");

    protected override DateTimeOffset HistoryStart => PlantClock.ShiftStart;

    protected override DateTimeOffset HistoryEnd => PlantClock.Now;

    protected override Task<IEquipmentDataSource> CreateAsync()
    {
        Assert.True(ScenarioCatalog.TryGet("filler-low-fill", out var scenario));
        return Task.FromResult<IEquipmentDataSource>(new SimulatedEquipmentDataSource(scenario));
    }
}
