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

    // Mixed into the floor seed so the choice of generator draws apart from the generator's own draws.
    private const ulong GeneratorSalt = 0x6A09E667F3BCC909UL;

    /// <summary>
    /// The generator for floor <paramref name="floorNumber"/> of the run with seed <paramref name="runSeed"/>: a
    /// weighted random choice (<see cref="GeneratorWeights"/>) drawn from the floor's seed, so it is fixed by the
    /// run seed and floor number.
    /// </summary>
    public static GeneratorType GeneratorFor(ulong runSeed, int floorNumber)
    {
        var weights = GeneratorWeights(floorNumber);
        var random = new GameRandom(Seed(runSeed, floorNumber) ^ GeneratorSalt);
        var roll = random.NextInt(0, weights.Sum(weight => weight.Weight));
        foreach (var (generator, weight) in weights)
        {
            roll -= weight;
            if (roll < 0)
            {
                return generator;
            }
        }

        throw new InvalidOperationException("The weights do not cover the roll.");
    }

    /// <summary>
    /// How likely each generator is on a floor, as weights out of 100. Caves take 10 on floor 1 and 5 more each
    /// floor down, to 50 on floor 9; BSP and MST rooms split the rest evenly, BSP taking any odd one. Floor 10 is
    /// always room-based, for its boss arena.
    /// </summary>
    /// <returns>One weight per generator, in enum order: a fixed order, never a hash order (ADR-0003).</returns>
    public static ValueList<GeneratorWeight> GeneratorWeights(int floorNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(floorNumber, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(floorNumber, Count);

        var cave = floorNumber == Count ? 0 : 5 + 5 * floorNumber;
        var rooms = 100 - cave;
        return new ValueList<GeneratorWeight>(
        [
            new(GeneratorType.Bsp, rooms - rooms / 2),
            new(GeneratorType.Mst, rooms / 2),
            new(GeneratorType.Cave, cave),
        ]);
    }

    /// <summary>Floor <paramref name="floorNumber"/> of the run with seed <paramref name="runSeed"/>.</summary>
    public static FloorMap Generate(ulong runSeed, int floorNumber) =>
        Generate(runSeed, floorNumber, GeneratorFor(runSeed, floorNumber));

    /// <summary>Floor <paramref name="floorNumber"/> of the run with seed <paramref name="runSeed"/>, laid out by <paramref name="generator"/>.</summary>
    public static FloorMap Generate(ulong runSeed, int floorNumber, GeneratorType generator) =>
        FloorGeneration.Generate(Seed(runSeed, floorNumber), floorNumber, generator, HasSafeArea(runSeed, floorNumber));

    /// <summary>
    /// Whether floor <paramref name="floorNumber"/> of the run has a safe area. The whole run's schedule follows from
    /// the run seed alone, so each floor can still be generated on its own (ADR-0003).
    /// </summary>
    /// <remarks>
    /// Floor 10 never has one, so floor 9 always does, and a floor after one without always does: no two floors in
    /// a row go without. Otherwise floor 1 has one with an even chance, and a floor after one with a safe area has
    /// one with a 1 in 4 chance. Forced floors push the share up, so that lower chance keeps it near half the floors.
    /// </remarks>
    public static bool HasSafeArea(ulong runSeed, int floorNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(floorNumber, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(floorNumber, Count);

        // A stream of its own, apart from every floor seed, drawn once per floor whether or not the draw decides.
        var random = new GameRandom(runSeed ^ 0x5AFE_A4EA_5AFE_A4EAUL);
        var previous = true;
        var current = false;
        for (var floor = 1; floor <= floorNumber; floor++)
        {
            var roll = random.NextInt(0, 4);
            current = floor switch
            {
                Count => false,
                Count - 1 => true,
                1 => roll < 2,
                _ => !previous || roll == 0,
            };
            previous = current;
        }

        return current;
    }
}

/// <summary>How likely a generator is to lay out a floor, relative to the other generators' weights.</summary>
public readonly record struct GeneratorWeight(GeneratorType Generator, int Weight);
