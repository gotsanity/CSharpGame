using Game.Core;

namespace Game.Tests.Generation;

/// <summary>Independent reference checks for generated floors: plain flood fill and breadth-first search.</summary>
internal static class GraphChecks
{
    /// <summary>Every walkable tile reachable from <paramref name="from"/> by orthogonal steps, the strictest kind of move.</summary>
    public static HashSet<Position> OrthogonallyReachable(TileMap tiles, Position from)
    {
        var seen = new HashSet<Position> { from };
        var frontier = new Queue<Position>([from]);
        while (frontier.TryDequeue(out var position))
        {
            foreach (var direction in new[] { Direction.North, Direction.East, Direction.South, Direction.West })
            {
                var next = position.Step(direction);
                if (tiles[next].IsWalkable() && seen.Add(next))
                {
                    frontier.Enqueue(next);
                }
            }
        }

        return seen;
    }

    /// <summary>Room-graph distance (in edges) from <paramref name="from"/> to every room id; unreachable rooms are absent.</summary>
    public static Dictionary<int, int> Distances(RoomGraph graph, int from)
    {
        var distances = new Dictionary<int, int> { [from] = 0 };
        var frontier = new Queue<int>([from]);
        while (frontier.TryDequeue(out var room))
        {
            foreach (var edge in graph.Edges)
            {
                var other = edge.A == room ? edge.B : edge.B == room ? edge.A : -1;
                if (other >= 0 && distances.TryAdd(other, distances[room] + 1))
                {
                    frontier.Enqueue(other);
                }
            }
        }

        return distances;
    }

    /// <summary>Why the floor's corridors do not match its room graph, or null if they match exactly.</summary>
    public static string? PhysicalMismatch(FloorMap floor)
    {
        // Each room's floor has the shape its generator gives it, so an opening the graph does not declare cannot
        // pass for part of the room.
        foreach (var room in floor.Rooms.Rooms)
        {
            if (ShapeMismatch(floor, room) is { } shape)
            {
                return shape;
            }
        }

        // Each room's floor is its own: a room that ran into another without passing a doorway would share tiles.
        var claimed = new Dictionary<Position, int>();
        foreach (var room in floor.Rooms.Rooms)
        {
            foreach (var tile in RoomFloor(floor, room))
            {
                if (!claimed.TryAdd(tile, room.Id))
                {
                    return $"rooms {claimed[tile]} and {room.Id} share floor at {tile}";
                }
            }
        }

        var networks = CorridorNetworks(floor);
        if (networks.FirstOrDefault(rooms => rooms.Count != 2) is { } odd)
        {
            return $"a corridor network touches rooms [{string.Join(", ", odd)}]";
        }

        var physical = networks.Select(rooms => (rooms.Min, rooms.Max)).Order().ToList();
        var graph = floor.Rooms.Edges.Select(edge => (edge.A, edge.B)).Order().ToList();
        if (!physical.SequenceEqual(graph))
        {
            return $"corridors join {string.Join(" ", physical)} but the graph has {string.Join(" ", graph)}";
        }

        foreach (var room in floor.Rooms.Rooms)
        {
            var degree = floor.Rooms.Edges.Count(edge => edge.A == room.Id || edge.B == room.Id);
            var openings = Openings(floor, room).Count;
            if (openings != degree)
            {
                return $"room {room.Id} has {openings} openings but {degree} corridors";
            }
        }

        return null;
    }

    /// <summary>
    /// Why a room's floor is not the shape its generator gives it, or null if it is. A BSP or MST room's floor is
    /// exactly its bounds. A cave chamber's floor is irregular but stays inside its zone, one tile in from each
    /// side: flooding it only that far must find the same floor as flooding it freely, or it leaks into the seams.
    /// </summary>
    public static string? ShapeMismatch(FloorMap floor, Room room)
    {
        var found = RoomFloor(floor, room);
        if (floor.Generator == GeneratorType.Cave)
        {
            var interior = new TileRect(room.Area.X + 1, room.Area.Y + 1, room.Area.Width - 2, room.Area.Height - 2);
            var confined = RoomFloor(floor, room, within: interior);
            return confined.SetEquals(found)
                ? null
                : $"chamber {room.Id} leaks out of its zone at {found.Except(confined).First()}";
        }

        var bounds = (
            from y in Enumerable.Range(room.Bounds.Y, room.Bounds.Height)
            from x in Enumerable.Range(room.Bounds.X, room.Bounds.Width)
            select new Position(x, y)).ToHashSet();
        return bounds.SetEquals(found) ? null : $"room {room.Id} has floor beyond its bounds at {found.Except(bounds).First()}";
    }

    /// <summary>
    /// A room's floor as the tiles show it: every walkable tile reached by 8-way flood fill (the way creatures move)
    /// from its bounds without passing through a doorway of the room graph, and staying inside
    /// <paramref name="within"/> if given. For a BSP or MST room that should be its bounds; for a cave chamber, the
    /// whole irregular chamber.
    /// </summary>
    public static HashSet<Position> RoomFloor(FloorMap floor, Room room, TileRect? within = null)
    {
        var doorways = floor.Rooms.Edges.SelectMany(edge => new[] { edge.DoorA, edge.DoorB }).ToHashSet();
        var seen = new HashSet<Position>();
        var frontier = new Queue<Position>();
        for (var y = room.Bounds.Y; y < room.Bounds.Bottom; y++)
        {
            for (var x = room.Bounds.X; x < room.Bounds.Right; x++)
            {
                var position = new Position(x, y);
                seen.Add(position);
                frontier.Enqueue(position);
            }
        }

        while (frontier.TryDequeue(out var position))
        {
            foreach (var direction in Enum.GetValues<Direction>())
            {
                var next = position.Step(direction);
                if (floor.Tiles[next].IsWalkable()
                    && !doorways.Contains(next)
                    && (within is not { } area || area.Contains(next))
                    && seen.Add(next))
                {
                    frontier.Enqueue(next);
                }
            }
        }

        return seen;
    }

    /// <summary>
    /// The corridor networks actually carved: walkable tiles outside every room's floor, grouped by 8-way flood fill
    /// (the way creatures move) that stops at room floor. For each network, the ids of the rooms whose floor it
    /// touches.
    /// </summary>
    public static List<SortedSet<int>> CorridorNetworks(FloorMap floor)
    {
        var roomAt = new Dictionary<Position, int>();
        foreach (var room in floor.Rooms.Rooms)
        {
            foreach (var position in RoomFloor(floor, room))
            {
                roomAt[position] = room.Id;
            }
        }

        int? RoomAt(Position position) => roomAt.TryGetValue(position, out var id) ? id : null;
        bool IsCorridor(Position position) => floor.Tiles[position].IsWalkable() && RoomAt(position) is null;

        var seen = new HashSet<Position>();
        var networks = new List<SortedSet<int>>();
        for (var y = 0; y < floor.Tiles.Height; y++)
        {
            for (var x = 0; x < floor.Tiles.Width; x++)
            {
                var origin = new Position(x, y);
                if (!IsCorridor(origin) || !seen.Add(origin))
                {
                    continue;
                }

                var touched = new SortedSet<int>();
                var frontier = new Queue<Position>([origin]);
                while (frontier.TryDequeue(out var position))
                {
                    foreach (var direction in Enum.GetValues<Direction>())
                    {
                        var next = position.Step(direction);
                        if (RoomAt(next) is { } room)
                        {
                            touched.Add(room);
                        }
                        else if (IsCorridor(next) && seen.Add(next))
                        {
                            frontier.Enqueue(next);
                        }
                    }
                }

                networks.Add(touched);
            }
        }

        return networks;
    }

    /// <summary>The walkable tiles next to a room's floor (8-way) that are not part of it: its openings.</summary>
    public static List<Position> Openings(FloorMap floor, Room room)
    {
        var inside = RoomFloor(floor, room);
        var openings = new HashSet<Position>();
        foreach (var position in inside)
        {
            foreach (var direction in Enum.GetValues<Direction>())
            {
                var next = position.Step(direction);
                if (!inside.Contains(next) && floor.Tiles[next].IsWalkable())
                {
                    openings.Add(next);
                }
            }
        }

        return [.. openings];
    }

    /// <summary>
    /// The pairs of rooms the floor's generator counts as adjacent, which corridors may join: for BSP, rooms whose
    /// areas touch, and for caves chambers whose zones touch; for MST, rooms whose centres are neighbours in the
    /// Delaunay triangulation.
    /// </summary>
    public static HashSet<(int A, int B)> AdjacentPairs(FloorMap floor)
    {
        var rooms = floor.Rooms.Rooms;
        return floor.Generator switch
        {
            GeneratorType.Bsp or GeneratorType.Cave => (
                from a in rooms
                from b in rooms
                where a.Id < b.Id && Touch(a.Area, b.Area)
                select (a.Id, b.Id)).ToHashSet(),
            GeneratorType.Mst => DelaunayPairs(rooms.Select(room => Centre(room.Bounds)).ToList()),
            _ => throw new ArgumentOutOfRangeException(nameof(floor), floor.Generator, "No adjacency rule for this generator."),
        };
    }

    /// <summary>A rectangle's centre in doubled coordinates, so it is always a whole number.</summary>
    public static (long X, long Y) Centre(TileRect rect) => (2L * rect.X + rect.Width - 1, 2L * rect.Y + rect.Height - 1);

    /// <summary>
    /// The edges of the Delaunay triangulation of <paramref name="points"/>, straight from the definition: a, b and c
    /// form a Delaunay triangle when no other point lies inside or on the circle through them. Exact integer
    /// arithmetic throughout. Asserts the points are in general position, where the triangulation is unique.
    /// </summary>
    /// <returns>Each edge once, lower index first.</returns>
    public static HashSet<(int A, int B)> DelaunayPairs(IReadOnlyList<(long X, long Y)> points)
    {
        var pairs = new HashSet<(int, int)>();
        for (var a = 0; a < points.Count; a++)
        {
            for (var b = a + 1; b < points.Count; b++)
            {
                for (var c = b + 1; c < points.Count; c++)
                {
                    var turn = Math.Sign(Cross(points[a], points[b], points[c]));
                    Assert.True(turn != 0, $"room centres {a}, {b} and {c} are collinear");
                    var empty = true;
                    for (var d = 0; d < points.Count; d++)
                    {
                        if (d == a || d == b || d == c)
                        {
                            continue;
                        }

                        var side = Int128.Sign(InCircle(points[a], points[b], points[c], points[d])) * turn;
                        Assert.True(side != 0, $"room centres {a}, {b}, {c} and {d} lie on one circle");
                        empty &= side < 0;
                    }

                    if (empty)
                    {
                        pairs.Add((a, b));
                        pairs.Add((b, c));
                        pairs.Add((a, c));
                    }
                }
            }
        }

        return pairs;
    }

    private static long Cross((long X, long Y) a, (long X, long Y) b, (long X, long Y) c) =>
        (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    /// <summary>Positive when d is inside the circle through a, b and c taken anticlockwise; zero when on it.</summary>
    private static Int128 InCircle((long X, long Y) a, (long X, long Y) b, (long X, long Y) c, (long X, long Y) d)
    {
        Int128 ax = a.X - d.X, ay = a.Y - d.Y, bx = b.X - d.X, by = b.Y - d.Y, cx = c.X - d.X, cy = c.Y - d.Y;
        return ((ax * ax) + (ay * ay)) * ((bx * cy) - (cx * by))
            - ((bx * bx) + (by * by)) * ((ax * cy) - (cx * ay))
            + ((cx * cx) + (cy * cy)) * ((ax * by) - (bx * ay));
    }

    /// <summary>Whether two areas share a stretch of border at least one tile long (touching corners do not count).</summary>
    public static bool Touch(TileRect a, TileRect b)
    {
        var sideBySide = (a.Right == b.X || b.Right == a.X) && Overlap(a.Y, a.Bottom, b.Y, b.Bottom) > 0;
        var stacked = (a.Bottom == b.Y || b.Bottom == a.Y) && Overlap(a.X, a.Right, b.X, b.Right) > 0;
        return sideBySide || stacked;
    }

    private static int Overlap(int start1, int end1, int start2, int end2) => Math.Min(end1, end2) - Math.Max(start1, start2);
}
