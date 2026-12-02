namespace Game.Core;

/// <summary>The floors of a run: how many there are, and how each one's seed and generator follow from the run seed.</summary>
public static class Floors
{
    /// <summary>A run is ten floors; there is no floor 11.</summary>
    public const int Count = 10;

    /// <summary>
    /// The seed floor <paramref name="floorNumber"/> is generated from: a pure function of the run seed and the
    /// floor number, so a floor is the same however the run reached it (ADR-0003).
    /// </summary>
    public static ulong Seed(ulong runSeed, int floorNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(floorNumber, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(floorNumber, Count);

        // Spread the floor number over all 64 bits, then let SplitMix64 scramble the combination.
        return new GameRandom(runSeed ^ ((ulong)floorNumber * 0xD1B54A32D192ED03UL)).NextUInt64();
    }

    /// <summary>The generator for a floor. Only BSP exists so far; the weighted choice per floor comes with MST and caves.</summary>
    public static GeneratorType GeneratorFor(int floorNumber) => GeneratorType.Bsp;

    /// <summary>Floor <paramref name="floorNumber"/> of the run with seed <paramref name="runSeed"/>.</summary>
    public static FloorMap Generate(ulong runSeed, int floorNumber) =>
        Generate(runSeed, floorNumber, GeneratorFor(floorNumber));

    /// <summary>Floor <paramref name="floorNumber"/> of the run with seed <paramref name="runSeed"/>, laid out by <paramref name="generator"/>.</summary>
    public static FloorMap Generate(ulong runSeed, int floorNumber, GeneratorType generator) =>
        FloorGeneration.Generate(Seed(runSeed, floorNumber), floorNumber, generator);
}
