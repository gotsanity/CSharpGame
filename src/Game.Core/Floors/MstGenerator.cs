namespace Game.Core;

/// <summary>
/// Rooms scattered over the map, a Delaunay triangulation of their centres, and its minimum spanning tree as the
/// corridors. The Delaunay edges left out of the tree are the loop candidates (design section 7).
/// </summary>
/// <remarks>
/// <para>
/// All geometry is exact integer arithmetic (ADR-0003). Room centres are kept in doubled coordinates so they are
/// whole numbers, and the orientation and in-circle predicates are evaluated with <see cref="long"/> and
/// <see cref="Int128"/>, far beyond what an 80 by 40 map can overflow. A room is only placed where its centre is in
/// general position with the rooms already there (no three centres on a line, no four on a circle), so the
/// triangulation is unique and can be taken straight from its definition: three centres form a triangle when no
/// other centre lies in the circle through them.
/// </para>
/// <para>
/// Delaunay neighbours can be anywhere relative to each other, so corridors are routed over the whole map by
/// breadth-first search, through tiles <see cref="RoomLayout.CanCarveCorridor"/> allows. If no corridor fits
/// between two rooms, that edge is left out of the tree and the next shortest edge that joins the two parts is
/// tried instead, so the room graph only ever holds corridors that were carved.
/// </para>
/// </remarks>
internal sealed class MstGenerator : IRoomGenerator
{
    // Every room's area is its floor, its wall ring and a ring of free tiles, so between the walls of any two rooms
    // there are always at least two free tiles for a corridor.
    private const int Margin = 2;

    private const int MinRoomWidth = 4;
    private const int MaxRoomWidth = 12;
    private const int MinRoomHeight = 3;
    private const int MaxRoomHeight = 7;

    private const int MinRooms = 7;
    private const int MaxRooms = 14;
    private const int PlacementTries = 400;

    private static readonly Direction[] Steps = [Direction.East, Direction.North, Direction.South, Direction.West];

    public RoomLayout? Build(GameRandom random)
    {
        var layout = new RoomLayout(BspGenerator.MapWidth, BspGenerator.MapHeight);
        var wanted = random.NextInt(MinRooms + 3, MaxRooms + 1);
        var centres = new List<Point>();
        for (var tries = 0; tries < PlacementTries && layout.Rooms.Count < wanted; tries++)
        {
            var width = random.NextInt(MinRoomWidth, MaxRoomWidth + 1);
            var height = random.NextInt(MinRoomHeight, MaxRoomHeight + 1);
            var x = random.NextInt(1 + Margin, layout.Width - 1 - Margin - width + 1);
            var y = random.NextInt(1 + Margin, layout.Height - 1 - Margin - height + 1);
            var bounds = new TileRect(x, y, width, height);
            var area = new TileRect(x - Margin, y - Margin, width + 2 * Margin, height + 2 * Margin);
            var centre = Centre(bounds);
            if (layout.Rooms.Exists(room => Overlap(room.Area, area)) || !InGeneralPosition(centres, centre))
            {
                continue;
            }

            layout.AddRoom(new Room(layout.Rooms.Count, bounds, area));
            centres.Add(centre);
        }

        if (layout.Rooms.Count < MinRooms)
        {
            return null;
        }

        // Kruskal's algorithm over the Delaunay edges, shortest first; ties go to the lower ids.
        var edges = Delaunay(centres)
            .OrderBy(pair => DistanceSquared(centres[pair.A], centres[pair.B]))
            .ThenBy(pair => pair.A)
            .ThenBy(pair => pair.B)
            .ToList();
        var parts = new int[centres.Count];
        for (var i = 0; i < parts.Length; i++)
        {
            parts[i] = i;
        }

        foreach (var pair in edges)
        {
            if (Find(parts, pair.A) != Find(parts, pair.B) && Join(layout, pair, random) is { } edge)
            {
                layout.Edges.Add(edge);
                parts[Find(parts, pair.A)] = Find(parts, pair.B);
            }
        }

        if (layout.Edges.Count != layout.Rooms.Count - 1)
        {
            return null;
        }

        layout.LoopCandidates.AddRange(edges.Where(pair => !layout.Edges.Exists(edge => edge.Pair == pair)));
        return layout;
    }

    /// <summary>
    /// Routes the shortest corridor that fits from a doorway in one room's wall to a doorway in the other's, or
    /// returns null if none does. A doorway is on a side of the wall, not a corner, and the corridor leaves it
    /// straight out from the room.
    /// </summary>
    public RoomEdge? Join(RoomLayout layout, RoomPair pair, GameRandom random)
    {
        var (a, b) = (layout.Rooms[pair.A], layout.Rooms[pair.B]);
        var targets = Doorways(layout, b).ToDictionary(door => door.Outside, door => door.Doorway);

        // Breadth-first from just outside every usable doorway of room A, in a random order so routes vary.
        var cameFrom = new Dictionary<Position, Position>();
        var frontier = new Queue<Position>();
        var starts = Doorways(layout, a).ToList();
        Shuffle(starts, random);
        foreach (var (doorway, outside) in starts)
        {
            if (cameFrom.TryAdd(outside, doorway))
            {
                frontier.Enqueue(outside);
            }
        }

        while (frontier.TryDequeue(out var position))
        {
            if (targets.TryGetValue(position, out var doorB))
            {
                // Walk back from room B's doorway to room A's, which is where the walk began.
                var tiles = new List<Position> { doorB };
                var at = position;
                while (IsOffWallRing(a, at))
                {
                    tiles.Add(at);
                    at = cameFrom[at];
                }

                tiles.Add(at);
                layout.CarveCorridor(tiles);
                return new RoomEdge(a.Id, b.Id, tiles[^1], doorB);
            }

            foreach (var direction in Steps)
            {
                var next = position.Step(direction);
                if (!cameFrom.ContainsKey(next) && layout.CanCarveCorridor(next))
                {
                    cameFrom[next] = position;
                    frontier.Enqueue(next);
                }
            }
        }

        return null;
    }

    /// <summary>Whether <paramref name="position"/> is outside <paramref name="room"/> and its wall ring, so not its doorway.</summary>
    private static bool IsOffWallRing(Room room, Position position)
    {
        var bounds = room.Bounds;
        var withinWalls = position.X >= bounds.X - 1 && position.X <= bounds.Right
            && position.Y >= bounds.Y - 1 && position.Y <= bounds.Bottom;
        return !withinWalls;
    }

    /// <summary>The doorways a corridor could use in <paramref name="room"/>'s wall, each with the tile straight outside it.</summary>
    private static IEnumerable<(Position Doorway, Position Outside)> Doorways(RoomLayout layout, Room room) =>
        WallSides(room).Where(door => layout.CanCarveDoorway(room, door.Doorway) && layout.CanCarveCorridor(door.Outside));

    private static IEnumerable<(Position Doorway, Position Outside)> WallSides(Room room)
    {
        var bounds = room.Bounds;
        for (var x = bounds.X; x < bounds.Right; x++)
        {
            yield return (new Position(x, bounds.Y - 1), new Position(x, bounds.Y - 2));
            yield return (new Position(x, bounds.Bottom), new Position(x, bounds.Bottom + 1));
        }

        for (var y = bounds.Y; y < bounds.Bottom; y++)
        {
            yield return (new Position(bounds.X - 1, y), new Position(bounds.X - 2, y));
            yield return (new Position(bounds.Right, y), new Position(bounds.Right + 1, y));
        }
    }

    /// <summary>The edges of the Delaunay triangulation of centres in general position, each once, in a stable order.</summary>
    private static List<RoomPair> Delaunay(List<Point> centres)
    {
        var pairs = new List<RoomPair>();
        for (var a = 0; a < centres.Count; a++)
        {
            for (var b = a + 1; b < centres.Count; b++)
            {
                for (var c = b + 1; c < centres.Count; c++)
                {
                    var turn = Math.Sign(Cross(centres[a], centres[b], centres[c]));
                    var empty = true;
                    for (var d = 0; d < centres.Count && empty; d++)
                    {
                        empty = d == a || d == b || d == c
                            || Int128.Sign(InCircle(centres[a], centres[b], centres[c], centres[d])) * turn < 0;
                    }

                    if (empty)
                    {
                        AddOnce(pairs, new RoomPair(a, b));
                        AddOnce(pairs, new RoomPair(b, c));
                        AddOnce(pairs, new RoomPair(a, c));
                    }
                }
            }
        }

        return pairs;
    }

    private static void AddOnce(List<RoomPair> pairs, RoomPair pair)
    {
        if (!pairs.Contains(pair))
        {
            pairs.Add(pair);
        }
    }

    /// <summary>Whether <paramref name="centre"/> is on no line through two of <paramref name="centres"/> and no circle through three.</summary>
    private static bool InGeneralPosition(List<Point> centres, Point centre)
    {
        for (var a = 0; a < centres.Count; a++)
        {
            for (var b = a + 1; b < centres.Count; b++)
            {
                if (Cross(centres[a], centres[b], centre) == 0)
                {
                    return false;
                }

                for (var c = b + 1; c < centres.Count; c++)
                {
                    if (InCircle(centres[a], centres[b], centres[c], centre) == 0)
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    /// <summary>A room's centre in doubled coordinates, so it is always a whole number.</summary>
    private static Point Centre(TileRect bounds) => new((2L * bounds.X) + bounds.Width - 1, (2L * bounds.Y) + bounds.Height - 1);

    private static long DistanceSquared(Point a, Point b) => ((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>Twice the signed area of the triangle a, b, c: positive one way round, negative the other, zero on a line.</summary>
    private static long Cross(Point a, Point b, Point c) => ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));

    /// <summary>
    /// The in-circle determinant: when a, b, c turn the way <see cref="Cross"/> calls positive, positive if d is
    /// inside their circle, negative if outside, zero if on it.
    /// </summary>
    private static Int128 InCircle(Point a, Point b, Point c, Point d)
    {
        Int128 ax = a.X - d.X, ay = a.Y - d.Y, bx = b.X - d.X, by = b.Y - d.Y, cx = c.X - d.X, cy = c.Y - d.Y;
        return (((ax * ax) + (ay * ay)) * ((bx * cy) - (cx * by)))
            - (((bx * bx) + (by * by)) * ((ax * cy) - (cx * ay)))
            + (((cx * cx) + (cy * cy)) * ((ax * by) - (bx * ay)));
    }

    private static int Find(int[] parts, int room)
    {
        while (parts[room] != room)
        {
            room = parts[room] = parts[parts[room]];
        }

        return room;
    }

    private static bool Overlap(TileRect a, TileRect b) =>
        a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;

    private static void Shuffle<T>(List<T> items, GameRandom random)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = random.NextInt(0, i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private readonly record struct Point(long X, long Y);
}
