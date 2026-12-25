namespace PlantOps.Simulator;

/// <summary>Fixed plant time, so results never depend on when the program runs.</summary>
public static class PlantClock
{
    public static readonly DateTimeOffset ShiftStart = At(6, 0);

    /// <summary>The simulated "now".</summary>
    public static readonly DateTimeOffset Now = At(14, 0);

    internal static DateTimeOffset At(int hour, int minute) => new(2026, 1, 15, hour, minute, 0, TimeSpan.Zero);
}
