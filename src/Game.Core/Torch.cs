namespace Game.Core;

/// <summary>The SRD torch: bright light out to 20 ft, dim light 20 ft beyond that, burning for one hour.</summary>
public static class Torch
{
    public const int BrightFeet = 20;

    /// <summary>The outer edge of the dim light, measured from the torch.</summary>
    public const int DimFeet = 40;

    /// <summary>One real hour of world time (ADR-0001). Paused time does not burn the torch.</summary>
    public const int BurnTicks = 60 * 60 * Run.TicksPerSecond;
}
