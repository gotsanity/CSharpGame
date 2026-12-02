using System.Collections.Immutable;

namespace Game.Core;

public enum Tile
{
    Wall,
    Floor,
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
        if (width < 3 || height < 3)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "A room needs at least one floor tile inside its walls.");
        }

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

    public bool Equals(TileMap? other) =>
        other is not null
        && Width == other.Width
        && Height == other.Height
        && _tiles.AsSpan().SequenceEqual(other._tiles.AsSpan());

    public override bool Equals(object? obj) => Equals(obj as TileMap);

    public override int GetHashCode() => HashCode.Combine(Width, Height);
}
