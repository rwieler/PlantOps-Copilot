using System.Diagnostics.CodeAnalysis;
using PlantOps.Domain;
using static PlantOps.Simulator.PlantClock;
using static PlantOps.Simulator.PlantLine;

namespace PlantOps.Simulator;

/// <summary>
/// The available failure scenarios. Alarms and notes describe symptoms only; finding the cause
/// requires combining them with readings and the manuals.
/// </summary>
public static class ScenarioCatalog
{
    public static IReadOnlyList<Scenario> All { get; } =
    [
        // Pressure across the filter rises while product pressure and fill volume fall.
        new Scenario
        {
            Id = "filler-low-fill",
            GroundTruth = new("clogged-product-filter", Filler, "The product filter of FILLER-03 is clogged."),
            Drifts =
            [
                new(Filler, "filter_differential_pressure", At(9, 0), At(13, 20), 1.4),
                new(Filler, "product_pressure", At(10, 0), At(13, 20), 1.5),
                new(Filler, "fill_volume", At(11, 0), At(13, 20), 484),
            ],
            Stop = new(Filler, At(13, 20)),
            Alarms =
            [
                new(Filler, "FIL-103", AlarmSeverity.Medium, "Product pressure below setpoint", At(12, 25)),
                new(Filler, "FIL-101", AlarmSeverity.High, "Fill volume below lower limit, machine stopped", At(13, 20)),
            ],
            Notes = [Note(Filler, At(12, 40), "Fill volume setpoint checked, unchanged at 500 ml.")],
        },

        // The filler stops, but the fault is on the conveyor that feeds it.
        new Scenario
        {
            Id = "filler-starved",
            GroundTruth = new("conveyor-obstruction", Conveyor, "An obstruction on CONV-01 stops bottles from reaching FILLER-03."),
            Drifts =
            [
                new(Conveyor, "motor_current", At(13, 0), At(13, 18), 8.9),
                new(Conveyor, "belt_speed", At(13, 5), At(13, 18), 0),
                new(Filler, "infeed_bottle_count", At(13, 10), At(13, 20), 0),
            ],
            Stop = new(Conveyor, At(13, 18)),
            Alarms =
            [
                new(Conveyor, "CNV-201", AlarmSeverity.Medium, "Drive overload", At(13, 18)),
                new(Filler, "FIL-110", AlarmSeverity.High, "No bottles at infeed, machine waiting", At(13, 20)),
            ],
            Notes = [Note(Filler, At(13, 30), "Filler reset attempted twice, it does not restart.")],
        },

        // Torque scatter and clutch temperature rise; adjusting the setpoint helps only briefly.
        new Scenario
        {
            Id = "capper-torque",
            GroundTruth = new("worn-capper-clutch", Capper, "The torque clutch of CAPPER-04 is worn."),
            Drifts =
            [
                new(Capper, "torque_deviation", At(8, 30), At(13, 45), 0.42),
                new(Capper, "clutch_temperature", At(8, 30), At(13, 45), 68),
            ],
            Alarms =
            [
                new(Capper, "CAP-302", AlarmSeverity.High, "Closing torque variation above limit", At(12, 10)),
            ],
            Notes =
            [
                Note(Capper, At(12, 20), "Torque setpoint adjusted."),
                Note(Capper, At(12, 55), "Variation is back after the setpoint adjustment. Same cap lot as yesterday."),
            ],
        },

        // Sensor signal fades while web tension stays normal.
        new Scenario
        {
            Id = "labeler-offset",
            GroundTruth = new("dirty-label-sensor", Labeler, "The label sensor lens of LABELER-05 is dirty."),
            Drifts =
            [
                new(Labeler, "sensor_signal_strength", At(7, 30), At(13, 40), 41),
                new(Labeler, "label_offset", At(10, 0), At(13, 40), 3.6),
            ],
            Alarms =
            [
                new(Labeler, "LAB-401", AlarmSeverity.Medium, "Label position out of tolerance", At(12, 35)),
            ],
            Notes = [Note(Labeler, At(12, 50), "Label roll replaced, position is still out of tolerance.")],
        },

        // Inlet pressure falls and vibration rises before the outlet pressure is lost.
        new Scenario
        {
            Id = "rinser-low-pressure",
            GroundTruth = new("pump-cavitation", Rinser, "The pump of RINSER-02 is cavitating because of low inlet pressure."),
            Drifts =
            [
                new(Rinser, "pump_inlet_pressure", At(10, 30), At(13, 10), 0.08),
                new(Rinser, "pump_vibration", At(11, 0), At(13, 10), 7.4),
                new(Rinser, "water_pressure", At(11, 30), At(13, 10), 1.6),
                new(Filler, "infeed_bottle_count", At(13, 11), At(13, 14), 0),
            ],
            Stop = new(Rinser, At(13, 10)),
            Alarms =
            [
                new(Rinser, "RIN-203", AlarmSeverity.Medium, "Pump vibration above limit", At(12, 15)),
                new(Rinser, "RIN-201", AlarmSeverity.High, "Rinse water pressure low, machine stopped", At(13, 10)),
            ],
            Notes = [Note(Rinser, At(12, 30), "Rattling noise reported near the pump. Spray nozzles inspected, no findings.")],
        },
    ];

    public static bool TryGet(string? id, [NotNullWhen(true)] out Scenario? scenario)
    {
        scenario = All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
        return scenario is not null;
    }

    private static EquipmentEvent Note(EquipmentId id, DateTimeOffset at, string text) =>
        new(at, id, EquipmentEventType.OperatorNote, text);
}
