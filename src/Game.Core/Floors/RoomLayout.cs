namespace Game.Core;

/// <summary>
/// A room-based generator's work in progress: a grid being carved, its rooms, the corridors joining them, and
/// the pairs of adjacent rooms that could be joined to make loops.
/// </summary>
/// <remarks>
/// The layout keeps the room graph truthful: corridors are carved only where <see cref="CanCarveCorridor"/>
/// allows, so a corridor never touches a third room's floor or another corridor, even diagonally. Each
/// corridor's tiles therefore join exactly the two rooms of its edge, through one doorway in each room's wall.
/// </remarks>
internal sealed class RoomLayout
{
    private readonly Tile[] _tiles;

    // Tiles a corridor may not run through: every room's floor and wall ring. Doorways are the one exception.
    private readonly bool[] _rooms;
    private readonly bool[] _corridors;

    public RoomLayout(int width, int height)
    {
        Width = width;
        Height = height;
        _tiles = new Tile[width * height];
        Array.Fill(_tiles, Tile.Wall);
        _rooms = new bool[width * height];
        _corridors = new bool[width * height];
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>The rooms, indexed by id.</summary>
    public List<Room> Rooms { get; } = [];

    /// <summary>The corridors carved so far. A generator hands over a spanning tree; loops are added to it.</summary>
    public List<RoomEdge> Edges { get; } = [];

    /// <summary>Pairs of adjacent rooms not yet joined, from which loops are chosen. In a stable order.</summary>
    public List<RoomPair> LoopCandidates { get; } = [];

    /// <summary>Adds a room and carves its floor. Its walls stay solid until corridors put doorways in them.</summary>
    public void AddRoom(Room room)
    {
        if (room.Id != Rooms.Count)
        {
            throw new ArgumentException("Rooms are added in id order.", nameof(room));
        }

        Rooms.Add(room);
        var bounds = room.Bounds;
        for (var y = bounds.Y - 1; y <= bounds.Bottom; y++)
        {
            for (var x = bounds.X - 1; x <= bounds.Right; x++)
            {
                var position = new Position(x, y);
                CheckInside(position);
                _rooms[Index(position)] = true;
                if (bounds.Contains(position))
                {
                    _tiles[Index(position)] = Tile.Floor;
                }
            }
        }
    }

    /// <summary>
    /// Adds a room whose floor is an irregular chamber rather than its bounds, and carves that floor. The tiles
    /// around the chamber, diagonals included, are its wall, which corridors keep out of as they do a room's.
    /// </summary>
    /// <param name="room">The room, whose bounds lie inside <paramref name="floor"/>.</param>
    /// <param name="floor">Every floor tile of the chamber.</param>
    public void AddChamber(Room room, IReadOnlyCollection<Position> floor)
    {
        if (room.Id != Rooms.Count)
        {
            throw new ArgumentException("Rooms are added in id order.", nameof(room));
        }

        var tiles = floor.ToHashSet();
        for (var y = room.Bounds.Y; y < room.Bounds.Bottom; y++)
        {
            for (var x = room.Bounds.X; x < room.Bounds.Right; x++)
            {
                if (!tiles.Contains(new Position(x, y)))
                {
                    throw new ArgumentException("A chamber's bounds must lie inside its floor.", nameof(room));
                }
            }
        }

        Rooms.Add(room);
        foreach (var position in floor)
        {
            CheckInside(position);
            _tiles[Index(position)] = Tile.Floor;
            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    var near = new Position(position.X + dx, position.Y + dy);
                    CheckInside(near);
                    _rooms[Index(near)] = true;
                }
            }
        }
    }

    /// <summary>Strews rubble on a room's floor tile, making it difficult terrain.</summary>
    public void PlaceRubble(Position position)
    {
        CheckInside(position);
        if (_tiles[Index(position)] != Tile.Floor || _corridors[Index(position)])
        {
            throw new InvalidOperationException($"Rubble goes on room floor, and {position} is not.");
        }

        _tiles[Index(position)] = Tile.Rubble;
    }

    /// <summary>
    /// Whether a corridor may run through <paramref name="position"/>: inside the outer wall, clear of every room
    /// and its walls, and with no other corridor on it or any of the eight tiles around it.
    /// </summary>
    public bool CanCarveCorridor(Position position) =>
        IsInside(position) && !_rooms[Index(position)] && IsClearOfCorridors(position);

    /// <summary>Whether a doorway may go in <paramref name="room"/>'s wall at <paramref name="position"/>.</summary>
    public bool CanCarveDoorway(Room room, Position position)
    {
        var bounds = room.Bounds;
        var onSide = (position.X == bounds.X - 1 || position.X == bounds.Right) && position.Y >= bounds.Y && position.Y < bounds.Bottom;
        var onEnd = (position.Y == bounds.Y - 1 || position.Y == bounds.Bottom) && position.X >= bounds.X && position.X < bounds.Right;
        return (onSide || onEnd) && IsClearOfCorridors(position);
    }

    /// <summary>Carves a corridor: its tiles, doorways included. The caller has checked every tile may be carved.</summary>
    public void CarveCorridor(IEnumerable<Position> tiles)
    {
        foreach (var position in tiles)
        {
            CheckInside(position);
            _tiles[Index(position)] = Tile.Floor;
            _corridors[Index(position)] = true;
        }
    }

    public TileMap ToTileMap() => TileMap.FromTiles(Width, Height, _tiles);

    /// <summary>Whether no corridor is on <paramref name="position"/> or any of the eight tiles around it.</summary>
    public bool IsClearOfCorridors(Position position)
    {
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                var near = new Position(position.X + dx, position.Y + dy);
                if (IsInside(near) && _corridors[Index(near)])
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Inside the outer ring of wall, which is never carved.</summary>
    private bool IsInside(Position position) =>
        position.X > 0 && position.Y > 0 && position.X < Width - 1 && position.Y < Height - 1;

    private void CheckInside(Position position)
    {
        if (!IsInside(position))
        {
            throw new InvalidOperationException($"{position} is on or beyond the outer wall.");
        }
    }

    private int Index(Position position) => position.Y * Width + position.X;
}

/// <summary>
/// A floor generator that lays out rooms joined in a tree (BSP, MST, or cave chambers), for the shared loop and
/// placement steps.
/// </summary>
internal interface IRoomGenerator
{
    /// <summary>
    /// Lays out rooms joined by corridors along a spanning tree, and lists the other pairs of adjacent rooms as
    /// loop candidates. Null if the rooms could not all be joined, so the floor must be laid out again.
    /// </summary>
    RoomLayout? Build(GameRandom random);

    /// <summary>Carves a corridor joining a loop candidate's rooms: the new edge, or null if no corridor fits.</summary>
    RoomEdge? Join(RoomLayout layout, RoomPair pair, GameRandom random);
}
