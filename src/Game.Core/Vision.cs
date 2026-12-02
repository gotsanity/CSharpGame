using System.Collections.Immutable;

namespace Game.Core;

/// <summary>A light shining from a tile: bright out to one distance, dim beyond it out to another, in tiles.</summary>
internal readonly record struct LightSource(Position At, int BrightTiles, int DimTiles);

/// <summary>
/// Works out what a creature can see: which tiles the lights on the floor reach, which tiles are in the
/// creature's line of sight, and how darkvision changes what it sees. Integer maths only (ADR-0003).
/// </summary>
/// <remarks>
/// Distances are counted in tiles the way movement counts them: a diagonal step is 5 ft like any other
/// (Chebyshev distance), so "within 20 ft" means within 4 steps.
/// </remarks>
internal static class Vision
{
    public const int FeetPerTile = 5;

    public static Sight SightOf(TileMap map, Position eye, int darkvisionFeet, IEnumerable<LightSource> lights)
    {
        var light = new Light[map.Width * map.Height];
        foreach (var source in lights)
        {
            FieldOfView.Compute(map, source.At, source.DimTiles, tile =>
            {
                var level = Distance(source.At, tile) <= source.BrightTiles ? Light.Bright : Light.Dim;
                ref var lit = ref light[Index(map, tile)];
                lit = level > lit ? level : lit;
            });
        }

        var darkvisionTiles = darkvisionFeet / FeetPerTile;
        var seen = new byte[map.Width * map.Height];
        FieldOfView.Compute(map, eye, int.MaxValue, tile =>
        {
            var level = light[Index(map, tile)];
            if (darkvisionTiles > 0 && Distance(eye, tile) <= darkvisionTiles)
            {
                // SRD darkvision: dim light is seen as bright, and darkness as dim.
                level = level == Light.Dark ? Light.Dim : Light.Bright;
            }

            if (level > Light.Dark || tile == eye)
            {
                seen[Index(map, tile)] = (byte)(1 + (int)level);
            }
        });

        return new Sight(map.Width, map.Height, ImmutableArray.Create(seen));
    }

    /// <summary>Distance in tiles, where a diagonal step counts as one (5 ft).</summary>
    public static int Distance(Position a, Position b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    private static int Index(TileMap map, Position tile) => tile.Y * map.Width + tile.X;
}

/// <summary>
/// Symmetric shadowcasting (Albert Ford's algorithm): walls block sight, and if a floor tile A can see floor
/// tile B then B can see A. Slopes are exact fractions of integers, so the result is the same on every platform.
/// </summary>
internal static class FieldOfView
{
    /// <summary>
    /// Calls <paramref name="reveal"/> once or more for every tile on the floor in line of sight of
    /// <paramref name="origin"/> and within <paramref name="range"/> tiles, the origin included. Walls that
    /// bound the view are revealed; tiles behind them are not.
    /// </summary>
    public static void Compute(TileMap map, Position origin, int range, Action<Position> reveal)
    {
        if (map.Contains(origin))
        {
            reveal(origin);
        }

        for (var quadrant = 0; quadrant < 4; quadrant++)
        {
            new QuadrantScan(map, origin, quadrant, range, reveal).Scan(new Row(1, new Slope(-1, 1), new Slope(1, 1)));
        }
    }

    /// <summary>A slope as a fraction with a positive denominator.</summary>
    private readonly record struct Slope(int Numerator, int Denominator);

    private readonly record struct Row(int Depth, Slope Start, Slope End)
    {
        // round_ties_up(depth * start) and round_ties_down(depth * end), in integers.
        public int MinColumn => FloorDiv((2 * Depth * Start.Numerator) + Start.Denominator, 2 * Start.Denominator);

        public int MaxColumn => CeilDiv((2 * Depth * End.Numerator) - End.Denominator, 2 * End.Denominator);

        public Row Next() => this with { Depth = Depth + 1 };

        /// <summary>Whether a floor tile's centre lies inside this row's slopes, so sight is symmetric.</summary>
        public bool IsSymmetric(int column) =>
            column * Start.Denominator >= Depth * Start.Numerator
            && column * End.Denominator <= Depth * End.Numerator;
    }

    private readonly struct QuadrantScan(TileMap map, Position origin, int quadrant, int range, Action<Position> reveal)
    {
        public void Scan(Row row)
        {
            if (row.Depth > range)
            {
                return;
            }

            bool? previousIsWall = null;
            for (var column = row.MinColumn; column <= row.MaxColumn; column++)
            {
                var tile = Transform(row.Depth, column);
                var isWall = map[tile] == Tile.Wall;
                if ((isWall || row.IsSymmetric(column)) && map.Contains(tile))
                {
                    reveal(tile);
                }

                if (previousIsWall == true && !isWall)
                {
                    row = row with { Start = SlopeAt(row.Depth, column) };
                }

                if (previousIsWall == false && isWall)
                {
                    Scan(row.Next() with { End = SlopeAt(row.Depth, column) });
                }

                previousIsWall = isWall;
            }

            if (previousIsWall == false)
            {
                Scan(row.Next());
            }
        }

        private static Slope SlopeAt(int depth, int column) => new((2 * column) - 1, 2 * depth);

        private Position Transform(int depth, int column) => quadrant switch
        {
            0 => new Position(origin.X + column, origin.Y - depth), // north
            1 => new Position(origin.X + depth, origin.Y + column), // east
            2 => new Position(origin.X + column, origin.Y + depth), // south
            _ => new Position(origin.X - depth, origin.Y + column), // west
        };
    }

    private static int FloorDiv(int numerator, int denominator) =>
        numerator >= 0 ? numerator / denominator : -((-numerator + denominator - 1) / denominator);

    private static int CeilDiv(int numerator, int denominator) => -FloorDiv(-numerator, denominator);
}
