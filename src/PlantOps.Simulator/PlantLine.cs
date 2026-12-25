using PlantOps.Domain;

namespace PlantOps.Simulator;

/// <summary>A signal and how it behaves while the machine is healthy.</summary>
internal sealed record SignalProfile(string Name, string Unit, double Nominal, double Jitter, int Decimals = 2);

internal sealed record MachineProfile(Equipment Equipment, IReadOnlyList<SignalProfile> Signals);

/// <summary>The fictional bottling line, in flow order.</summary>
internal static class PlantLine
{
    public static readonly EquipmentId Depalletizer = EquipmentId.Parse("DEPAL-01");
    public static readonly EquipmentId Rinser = EquipmentId.Parse("RINSER-02");
    public static readonly EquipmentId Conveyor = EquipmentId.Parse("CONV-01");
    public static readonly EquipmentId Filler = EquipmentId.Parse("FILLER-03");
    public static readonly EquipmentId Capper = EquipmentId.Parse("CAPPER-04");
    public static readonly EquipmentId Labeler = EquipmentId.Parse("LABELER-05");
    public static readonly EquipmentId Packer = EquipmentId.Parse("PACKER-06");

    public static readonly IReadOnlyList<MachineProfile> Machines =
    [
        new(new Equipment(Depalletizer, "Depalletizer", null),
        [
            new("gripper_pressure", "bar", 5.5, 0.1),
            new("lift_motor_current", "A", 7.8, 0.3),
        ]),
        new(new Equipment(Rinser, "Bottle rinser", Depalletizer),
        [
            new("water_pressure", "bar", 3.0, 0.08),
            new("pump_inlet_pressure", "bar", 0.6, 0.03),
            new("pump_vibration", "mm/s", 1.8, 0.15),
        ]),
        new(new Equipment(Conveyor, "Filler infeed conveyor", Rinser),
        [
            new("motor_current", "A", 4.2, 0.2),
            new("belt_speed", "m/min", 38, 0.5),
        ]),
        new(new Equipment(Filler, "Rotary filler", Conveyor),
        [
            new("fill_volume", "ml", 500, 1.2),
            new("product_pressure", "bar", 2.4, 0.05),
            new("filter_differential_pressure", "bar", 0.3, 0.03),
            new("infeed_bottle_count", "bottles", 40, 3, Decimals: 0),
        ]),
        new(new Equipment(Capper, "Screw capper", Filler),
        [
            new("closing_torque", "Nm", 1.9, 0.04),
            new("torque_deviation", "Nm", 0.08, 0.01),
            new("clutch_temperature", "degC", 41, 1),
        ]),
        new(new Equipment(Labeler, "Labeler", Capper),
        [
            new("label_offset", "mm", 0.3, 0.1),
            new("sensor_signal_strength", "%", 92, 2),
            new("web_tension", "N", 22, 0.5),
        ]),
        new(new Equipment(Packer, "Case packer", Labeler),
        [
            new("vacuum_level", "kPa", -62, 1.5),
            new("glue_temperature", "degC", 165, 1.5),
        ]),
    ];
}
