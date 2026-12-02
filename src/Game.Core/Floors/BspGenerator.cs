namespace Game.Core;

/// <summary>
/// Binary space partitioning: split the map recursively, put a room in each leaf, and join the two halves of
/// every split with one corridor between rooms whose leaves touch. The result is a tree (design section 7).
/// </summary>
/// <remarks>
/// Each room sits at least two tiles inside its leaf, so between the facing walls of rooms in touching leaves
/// there are always at least two free tiles. A corridor leaves each room through a doorway in the wall that faces
/// the other room and keeps to the strip between those two walls, routed around the rooms and corridors already
/// there (<see cref="RoomLayout.CanCarveCorridor"/>).
/// </remarks>
internal sealed class BspGenerator : IRoomGenerator
{
    public const int MapWidth = 80;
    public const int MapHeight = 40;

    // A leaf holds a room of at least 3x3 floor tiles with a free ring and a wall ring on each side.
    private const int MinLeafWidth = 10;
    private const int MinLeafHeight = 7;
    private const int MinRoomSide = 3;

    // Leaves no bigger than this sometimes stop splitting early, so room sizes vary.
    private const int SmallLeafWidth = 20;
    private const int SmallLeafHeight = 12;

    private static readonly Direction[] Steps = [Direction.East, Direction.North, Direction.South, Direction.West];

    public RoomLayout? Build(GameRandom random)
    {
        var layout = new RoomLayout(MapWidth, MapHeight);
        var root = Split(new TileRect(1, 1, MapWidth - 2, MapHeight - 2), random);

        foreach (var leaf in root.Leaves())
        {
            layout.AddRoom(PlaceRoom(layout.Rooms.Count, leaf.Area, random));
        }

        if (!JoinSplits(root, layout, random))
        {
            return null;
        }

        for (var a = 0; a < layout.Rooms.Count; a++)
        {
            for (var b = a + 1; b < layout.Rooms.Count; b++)
            {
                var pair = new RoomPair(a, b);
                if (Touch(layout.Rooms[a].Area, layout.Rooms[b].Area) && !layout.Edges.Exists(edge => edge.Pair == pair))
                {
                    layout.LoopCandidates.Add(pair);
                }
            }
        }

        return layout;
    }

    public RoomEdge? Join(RoomLayout layout, RoomPair pair, GameRandom random)
    {
        var (a, b) = (layout.Rooms[pair.A], layout.Rooms[pair.B]);
        var sideBySide = (a.Area.Right == b.Area.X || b.Area.Right == a.Area.X) && Overlaps(a.Area.Y, a.Area.Bottom, b.Area.Y, b.Area.Bottom);
        var stacked = (a.Area.Bottom == b.Area.Y || b.Area.Bottom == a.Area.Y) && Overlaps(a.Area.X, a.Area.Right, b.Area.X, b.Area.Right);
        if (!sideBySide && !stacked)
        {
            throw new InvalidOperationException($"Rooms {pair} are not adjacent.");
        }

        return Route(layout, a, b, new Frame(Transposed: stacked), random);
    }

    private static Node Split(TileRect area, GameRandom random)
    {
        var canSplitAcross = area.Width >= 2 * MinLeafWidth;
        var canSplitDown = area.Height >= 2 * MinLeafHeight;
        var small = area.Width <= SmallLeafWidth && area.Height <= SmallLeafHeight;
        if ((!canSplitAcross && !canSplitDown) || (small && random.NextInt(0, 4) == 0))
        {
            return new Node(area, null, null);
        }

        // A terminal cell is about twice as tall as it is wide, so compare width with twice the height.
        bool across;
        if (!canSplitDown)
        {
            across = true;
        }
        else if (!canSplitAcross)
        {
            across = false;
        }
        else if (area.Width * 4 > area.Height * 2 * 5)
        {
            across = true;
        }
        else if (area.Height * 2 * 4 > area.Width * 5)
        {
            across = false;
        }
        else
        {
            across = random.NextInt(0, 2) == 0;
        }

        if (across)
        {
            var cut = random.NextInt(MinLeafWidth, area.Width - MinLeafWidth + 1);
            return new Node(
                area,
                Split(area with { Width = cut }, random),
                Split(new TileRect(area.X + cut, area.Y, area.Width - cut, area.Height), random));
        }
        else
        {
            var cut = random.NextInt(MinLeafHeight, area.Height - MinLeafHeight + 1);
            return new Node(
                area,
                Split(area with { Height = cut }, random),
                Split(new TileRect(area.X, area.Y + cut, area.Width, area.Height - cut), random));
        }
    }

    private static Room PlaceRoom(int id, TileRect leaf, GameRandom random)
    {
        // Two tiles in from each side of the leaf: a free ring, then the room's wall.
        var maxWidth = leaf.Width - 4;
        var maxHeight = leaf.Height - 4;
        var width = random.NextInt(Math.Max(MinRoomSide, maxWidth / 2), maxWidth + 1);
        var height = random.NextInt(Math.Max(MinRoomSide, maxHeight / 2), maxHeight + 1);
        var x = random.NextInt(leaf.X + 2, leaf.Right - 2 - width + 1);
        var y = random.NextInt(leaf.Y + 2, leaf.Bottom - 2 - height + 1);
        return new Room(id, new TileRect(x, y, width, height), leaf);
    }

    /// <summary>Joins the two halves of every split with one corridor between a touching pair of their rooms.</summary>
    /// <returns>False if some split could not be joined: no touching pair had room for a corridor.</returns>
    private bool JoinSplits(Node node, RoomLayout layout, GameRandom random)
    {
        if (node.First is not { } first || node.Second is not { } second)
        {
            return true;
        }

        if (!JoinSplits(first, layout, random) || !JoinSplits(second, layout, random))
        {
            return false;
        }

        var firstIds = RoomIds(first, layout);
        var secondIds = RoomIds(second, layout);
        var touching = (
            from a in firstIds
            from b in secondIds
            where Touch(layout.Rooms[a].Area, layout.Rooms[b].Area)
            select new RoomPair(a, b)).ToList();

        // The two halves share the whole split line, so some pair of their leaves always touches. Try the pairs in
        // a random order until one has room for a corridor.
        Shuffle(touching, random);
        foreach (var pair in touching)
        {
            if (Join(layout, pair, random) is { } edge)
            {
                layout.Edges.Add(edge);
                return true;
            }
        }

        return false;
    }

    private static List<int> RoomIds(Node node, RoomLayout layout)
    {
        var areas = node.Leaves().Select(leaf => leaf.Area).ToList();
        return layout.Rooms.Where(room => areas.Contains(room.Area)).Select(room => room.Id).ToList();
    }

    /// <summary>
    /// Routes a corridor between two rooms in touching leaves, or returns null if none fits. In the frame the rooms
    /// sit west and east of each other: the corridor leaves the west room through a doorway in its east wall,
    /// enters the east room through a doorway in its west wall, and in between keeps to the strip between those
    /// two walls. It takes the shortest route that stays clear of every other room and corridor.
    /// </summary>
    private static RoomEdge? Route(RoomLayout layout, Room a, Room b, Frame frame, GameRandom random)
    {
        var (west, east) = frame.Of(a.Area).X < frame.Of(b.Area).X ? (a, b) : (b, a);
        var westBounds = frame.Of(west.Bounds);
        var eastBounds = frame.Of(east.Bounds);
        var westWall = westBounds.Right;
        var eastWall = eastBounds.X - 1;
        var top = Math.Min(westBounds.Y, eastBounds.Y);
        var strip = new TileRect(westWall + 1, top, eastWall - westWall - 1, Math.Max(westBounds.Bottom, eastBounds.Bottom) - top);

        bool Open(Position position) => strip.Contains(position) && layout.CanCarveCorridor(frame.ToWorld(position));

        // Breadth-first from just outside every usable west doorway, in a random order so routes vary.
        var cameFrom = new Dictionary<Position, Position?>();
        var frontier = new Queue<Position>();
        var rows = Enumerable.Range(westBounds.Y, westBounds.Height).ToList();
        Shuffle(rows, random);
        foreach (var row in rows)
        {
            var outside = new Position(westWall + 1, row);
            if (layout.CanCarveDoorway(west, frame.ToWorld(outside with { X = westWall })) && Open(outside))
            {
                cameFrom[outside] = null;
                frontier.Enqueue(outside);
            }
        }

        while (frontier.TryDequeue(out var position))
        {
            var eastDoor = position with { X = eastWall };
            if (position.X == eastWall - 1
                && position.Y >= eastBounds.Y && position.Y < eastBounds.Bottom
                && layout.CanCarveDoorway(east, frame.ToWorld(eastDoor)))
            {
                // Walk back to the west doorway: east doorway first, west doorway last.
                var tiles = new List<Position> { eastDoor };
                for (Position? at = position; at is { } step; at = cameFrom[step])
                {
                    tiles.Add(step);
                }

                tiles.Add(tiles[^1] with { X = westWall });
                var world = tiles.Select(frame.ToWorld).ToList();
                layout.CarveCorridor(world);
                var (westDoorway, eastDoorway) = (world[^1], world[0]);
                return west.Id < east.Id
                    ? new RoomEdge(west.Id, east.Id, westDoorway, eastDoorway)
                    : new RoomEdge(east.Id, west.Id, eastDoorway, westDoorway);
            }

            foreach (var direction in Steps)
            {
                var next = position.Step(direction);
                if (!cameFrom.ContainsKey(next) && Open(next))
                {
                    cameFrom[next] = position;
                    frontier.Enqueue(next);
                }
            }
        }

        return null;
    }

    private static bool Overlaps(int start1, int end1, int start2, int end2) => Math.Min(end1, end2) > Math.Max(start1, start2);

    /// <summary>Whether two leaves share a stretch of border at least one tile long.</summary>
    private static bool Touch(TileRect a, TileRect b) =>
        ((a.Right == b.X || b.Right == a.X) && Overlaps(a.Y, a.Bottom, b.Y, b.Bottom))
        || ((a.Bottom == b.Y || b.Bottom == a.Y) && Overlaps(a.X, a.Right, b.X, b.Right));

    private static void Shuffle<T>(List<T> items, GameRandom random)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = random.NextInt(0, i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    /// <summary>
    /// The frame a corridor is routed in, so one routine serves both axes: rooms side by side are routed as they
    /// are, and rooms stacked north to south are routed with x and y swapped, which puts them west and east.
    /// </summary>
    private readonly record struct Frame(bool Transposed)
    {
        public TileRect Of(TileRect rect) => Transposed ? new TileRect(rect.Y, rect.X, rect.Height, rect.Width) : rect;

        public Position ToWorld(Position position) => Transposed ? new Position(position.Y, position.X) : position;
    }

    /// <summary>A node of the split tree: a leaf when it has no children.</summary>
    private sealed record Node(TileRect Area, Node? First, Node? Second)
    {
        public IEnumerable<Node> Leaves() =>
            First is null || Second is null ? [this] : First.Leaves().Concat(Second.Leaves());
    }
}
