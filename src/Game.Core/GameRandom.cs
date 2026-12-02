namespace Game.Core;

/// <summary>
/// The run's single seeded random-number generator (ADR-0003). SplitMix64: small, fast, and
/// fully specified here, so its sequence can never change under us with a runtime upgrade
/// the way <see cref="System.Random"/>'s seeded algorithm is allowed to.
/// </summary>
internal sealed class GameRandom
{
    private ulong _state;

    public GameRandom(ulong seed)
    {
        _state = seed;
    }

    public ulong NextUInt64()
    {
        var z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>A uniformly distributed integer in [<paramref name="minInclusive"/>, <paramref name="maxExclusive"/>).</summary>
    public int NextInt(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
        {
            throw new ArgumentOutOfRangeException(nameof(maxExclusive), "The range must not be empty.");
        }

        var range = (ulong)((long)maxExclusive - minInclusive);
        // Reject the top sliver of the 64-bit space so every value in range is equally likely.
        var limit = ulong.MaxValue - (ulong.MaxValue % range);
        ulong sample;
        do
        {
            sample = NextUInt64();
        }
        while (sample >= limit);

        return (int)(minInclusive + (long)(sample % range));
    }
}
