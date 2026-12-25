using System.Globalization;
using PlantOps.Domain;

namespace PlantOps.Simulator;

/// <summary>Everything that happened to one machine during the simulated shift.</summary>
internal sealed record MachineTimeline(EquipmentStatus Status, IReadOnlyList<EquipmentEvent> Events);

/// <summary>Turns a scenario and a seed into the full history of the line.</summary>
internal static class Timeline
{
    private static readonly TimeSpan SamplePeriod = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan PropagationDelay = TimeSpan.FromMinutes(2);

    public static IReadOnlyDictionary<EquipmentId, MachineTimeline> Build(Scenario scenario, int seed)
    {
        var result = new Dictionary<EquipmentId, MachineTimeline>();
        for (var position = 0; position < PlantLine.Machines.Count; position++)
        {
            // One generator per machine: changing one machine does not alter the others.
            var random = new Random(unchecked((seed * 397) ^ position));
            var machine = PlantLine.Machines[position];
            result.Add(machine.Equipment.Id, BuildMachine(machine, position, scenario, random));
        }

        return result;
    }

    private static MachineTimeline BuildMachine(MachineProfile machine, int position, Scenario scenario, Random random)
    {
        var id = machine.Equipment.Id;
        var (state, stoppedAt) = FinalState(position, scenario.Stop);
        var events = new List<EquipmentEvent>
        {
            new(PlantClock.ShiftStart, id, EquipmentEventType.StateChanged, "Shift started, state is Running"),
        };

        // A machine that is not running reports no new samples, so its last readings date from the stop.
        IReadOnlyList<Reading> readings = [];
        foreach (var time in SampleTimes(stoppedAt ?? PlantClock.Now.AddMinutes(-1)))
        {
            readings = [.. machine.Signals.Select(signal => Sample(id, signal, time, scenario, random))];
            events.Add(new(time, id, EquipmentEventType.Measurement, Describe(readings)));
        }

        if (stoppedAt is { } at)
        {
            events.Add(new(at, id, EquipmentEventType.StateChanged, $"State changed from Running to {state}"));
        }

        if (id == PlantLine.Packer)
        {
            // Unrelated and already resolved: present in every scenario as a distractor.
            events.Add(new(PlantClock.At(8, 12), id, EquipmentEventType.AlarmRaised, "Vacuum level low", "PCK-105"));
            events.Add(new(PlantClock.At(8, 20), id, EquipmentEventType.AlarmCleared, "Vacuum level low", "PCK-105"));
        }

        events.AddRange(scenario.Notes.Where(n => n.EquipmentId == id));
        events.AddRange(scenario.Alarms
            .Where(a => a.EquipmentId == id)
            .Select(a => new EquipmentEvent(a.RaisedAt, id, EquipmentEventType.AlarmRaised, a.Message, a.Code)));

        return new(
            new EquipmentStatus(machine.Equipment, state, PlantClock.Now, readings),
            [.. events.OrderBy(e => e.Timestamp)]); // OrderBy is stable, so ties keep insertion order.
    }

    /// <summary>A stop travels along the line: machines after it starve and machines before it block.</summary>
    private static (EquipmentState State, DateTimeOffset? StoppedAt) FinalState(int position, MachineStop? stop)
    {
        if (stop is null)
        {
            return (EquipmentState.Running, null);
        }

        var distance = position - PlantLine.Machines.Index()
            .First(m => m.Item.Equipment.Id == stop.EquipmentId).Index;
        var state = distance switch
        {
            0 => EquipmentState.Faulted,
            > 0 => EquipmentState.Starved,
            < 0 => EquipmentState.Blocked,
        };
        return (state, stop.At + (Math.Abs(distance) * PropagationDelay));
    }

    private static IEnumerable<DateTimeOffset> SampleTimes(DateTimeOffset last)
    {
        for (var time = PlantClock.ShiftStart; time < last; time += SamplePeriod)
        {
            yield return time;
        }

        yield return last;
    }

    private static Reading Sample(
        EquipmentId id, SignalProfile signal, DateTimeOffset time, Scenario scenario, Random random)
    {
        var value = signal.Nominal;
        var jitter = signal.Jitter * ((random.NextDouble() * 2) - 1);

        var drift = scenario.Drifts.FirstOrDefault(d => d.EquipmentId == id && d.Signal == signal.Name);
        if (drift is not null)
        {
            var progress = Math.Clamp((time - drift.Start) / (drift.End - drift.Start), 0, 1);
            value += (drift.EndValue - signal.Nominal) * progress;

            // A signal that ends at zero (stopped belt, empty infeed) must read exactly zero.
            jitter = progress >= 1 && drift.EndValue == 0 ? 0 : jitter;
        }

        return new(signal.Name, Math.Round(value + jitter, signal.Decimals), signal.Unit, DataQuality.Good, time);
    }

    private static string Describe(IReadOnlyList<Reading> readings) =>
        string.Join("; ", readings.Select(r => string.Create(CultureInfo.InvariantCulture, $"{r.Name}={r.Value} {r.Unit}")));
}
