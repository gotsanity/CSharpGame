namespace Game.Core;

/// <summary>Small helpers the floor generators share.</summary>
internal static class FloorGeometry
{
    /// <summary>The orthogonal steps, in the fixed order generators search them (ADR-0003).</summary>
    public static readonly Direction[] OrthogonalSteps = [Direction.East, Direction.North, Direction.South, Direction.West];

    /// <summary>Whether two areas share a stretch of border at least one tile long (touching corners do not count).</summary>
    public static bool Touch(TileRect a, TileRect b) =>
        ((a.Right == b.X || b.Right == a.X) && Overlaps(a.Y, a.Bottom, b.Y, b.Bottom))
        || ((a.Bottom == b.Y || b.Bottom == a.Y) && Overlaps(a.X, a.Right, b.X, b.Right));

    /// <summary>Whether the spans [start1, end1) and [start2, end2) share at least one tile.</summary>
    public static bool Overlaps(int start1, int end1, int start2, int end2) => Math.Min(end1, end2) > Math.Max(start1, start2);

    /// <summary>Shuffles <paramref name="items"/> in place (Fisher-Yates), drawing from <paramref name="random"/>.</summary>
    public static void Shuffle<T>(List<T> items, GameRandom random)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = random.NextInt(0, i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
