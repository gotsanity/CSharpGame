namespace Game.Core;

/// <summary>
/// A room-based generator's work in progress: a grid being carved, its rooms, the corridors joining them, and
/// the pairs of adjacent rooms that could be joined to make loops.
/// </summary>
internal sealed class RoomLayout
{
    private readonly Tile[] _tiles;

    public RoomLayout(int width, int height)
    {
        Width = width;
        Height = height;
        _tiles = new Tile[width * height];
        Array.Fill(_tiles, Tile.Wall);
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>The rooms, indexed by id.</summary>
    public List<Room> Rooms { get; } = [];

    /// <summary>The corridors carved so far. A generator hands over a spanning tree; loops are added to it.</summary>
    public List<RoomEdge> Edges { get; } = [];

    /// <summary>Pairs of adjacent rooms not yet joined, from which loops are chosen. In a stable order.</summary>
    public List<RoomEdge> LoopCandidates { get; } = [];

    public void Carve(Position position)
    {
        if (position.X <= 0 || position.Y <= 0 || position.X >= Width - 1 || position.Y >= Height - 1)
        {
            throw new InvalidOperationException($"Carving {position} would break the outer wall.");
        }

        _tiles[position.Y * Width + position.X] = Tile.Floor;
    }

    public void Carve(TileRect rect)
    {
        for (var y = rect.Y; y < rect.Bottom; y++)
        {
            for (var x = rect.X; x < rect.Right; x++)
            {
                Carve(new Position(x, y));
            }
        }
    }

    /// <summary>Carves a straight run from <paramref name="from"/> to <paramref name="to"/>, which share a row or a column.</summary>
    public void CarveLine(Position from, Position to)
    {
        var dx = Math.Sign(to.X - from.X);
        var dy = Math.Sign(to.Y - from.Y);
        if (dx != 0 && dy != 0)
        {
            throw new ArgumentException("A line must be straight.", nameof(to));
        }

        for (var position = from; position != to; position = new Position(position.X + dx, position.Y + dy))
        {
            Carve(position);
        }

        Carve(to);
    }

    public TileMap ToTileMap() => TileMap.FromTiles(Width, Height, _tiles);
}

/// <summary>A floor generator that lays out rooms joined in a tree (BSP now; MST later), for the shared loop and placement steps.</summary>
internal interface IRoomGenerator
{
    /// <summary>
    /// Lays out rooms and carves them, joined by corridors along a spanning tree, and lists the other pairs of
    /// adjacent rooms as loop candidates.
    /// </summary>
    RoomLayout Build(GameRandom random);

    /// <summary>Carves a corridor joining the two rooms of a loop candidate.</summary>
    void Join(RoomLayout layout, RoomEdge edge, GameRandom random);
}
