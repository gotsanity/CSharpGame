using System.Collections.Immutable;

namespace Game.Core;

public enum Tile
{
    Wall,
    Floor,

    /// <summary>Floor strewn with rubble: walkable and see-through, but difficult terrain.</summary>
    Rubble,
}

/// <summary>What each kind of tile means for creatures moving over it.</summary>
public static class TileRules
{
    /// <summary>Whether a creature can stand on and move into the tile: anything but wall.</summary>
    public static bool IsWalkable(this Tile tile) => tile != Tile.Wall;

    /// <summary>
    /// Whether the tile is difficult terrain, where every 5 ft moved into it costs 10 ft (SRD 5.2.1). Only rubble is.
    /// </summary>
    public static bool IsDifficult(this Tile tile) => tile == Tile.Rubble;
}

/// <summary>An immutable grid of tiles. Positions outside the grid read as <see cref="Tile.Wall"/>.</summary>
public sealed class TileMap : IEquatable<TileMap>
{
    private readonly ImmutableArray<Tile> _tiles;

    private TileMap(int width, int height, ImmutableArray<Tile> tiles)
    {
        Width = width;
        Height = height;
        _tiles = tiles;
    }

    public int Width { get; }

    public int Height { get; }

    public Tile this[Position position] => Contains(position) ? _tiles[position.Y * Width + position.X] : Tile.Wall;

    public bool Contains(Position position) =>
        position.X >= 0 && position.Y >= 0 && position.X < Width && position.Y < Height;

    /// <summary>A rectangular room: floor inside, wall on the outermost ring.</summary>
    public static TileMap Room(int width, int height)
    {
        // At least one floor tile inside the walls.
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 3, nameof(width));
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 3, nameof(height));

        var tiles = ImmutableArray.CreateBuilder<Tile>(width * height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var onEdge = x == 0 || y == 0 || x == width - 1 || y == height - 1;
                tiles.Add(onEdge ? Tile.Wall : Tile.Floor);
            }
        }

        return new TileMap(width, height, tiles.MoveToImmutable());
    }

    /// <summary>
    /// A hand-drawn floor, one string per row from north to south: <c>#</c> is wall, <c>.</c> is floor and
    /// <c>:</c> is rubble. Rows must all be the same length.
    /// </summary>
    public static TileMap FromRows(params IReadOnlyList<string> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0 || rows[0].Length == 0)
        {
            throw new ArgumentException("A floor needs at least one tile.", nameof(rows));
        }

        var width = rows[0].Length;
        var tiles = ImmutableArray.CreateBuilder<Tile>(width * rows.Count);
        foreach (var row in rows)
        {
            if (row.Length != width)
            {
                throw new ArgumentException("Every row must be the same length.", nameof(rows));
            }

            foreach (var glyph in row)
            {
                tiles.Add(glyph switch
                {
                    '#' => Tile.Wall,
                    '.' => Tile.Floor,
                    ':' => Tile.Rubble,
                    _ => throw new ArgumentException($"'{glyph}' is not a tile; use '#', '.' or ':'.", nameof(rows)),
                });
            }
        }

        return new TileMap(width, rows.Count, tiles.MoveToImmutable());
    }

    /// <summary>A grid from its tiles, row by row from the top.</summary>
    internal static TileMap FromTiles(int width, int height, IEnumerable<Tile> tiles)
    {
        ImmutableArray<Tile> grid = [.. tiles];
        if (grid.Length != width * height)
        {
            throw new ArgumentException($"A {width}x{height} grid needs {width * height} tiles, not {grid.Length}.", nameof(tiles));
        }

        return new TileMap(width, height, grid);
    }

    public bool Equals(TileMap? other) =>
        other is not null
        && Width == other.Width
        && Height == other.Height
        && _tiles.AsSpan().SequenceEqual(other._tiles.AsSpan());

    public override bool Equals(object? obj) => Equals(obj as TileMap);

    // Deterministic on purpose (ADR-0003): System.HashCode is seeded randomly per process.
    public override int GetHashCode() => unchecked((Width * 397) ^ Height);
}
