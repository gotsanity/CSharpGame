using Game.Core;

namespace Game.Tests.Generation;

/// <summary>Independent reference checks for generated floors: plain flood fill and breadth-first search.</summary>
internal static class GraphChecks
{
    /// <summary>Every floor tile reachable from <paramref name="from"/> by orthogonal steps, the strictest kind of move.</summary>
    public static HashSet<Position> OrthogonallyReachable(TileMap tiles, Position from)
    {
        var seen = new HashSet<Position> { from };
        var frontier = new Queue<Position>([from]);
        while (frontier.TryDequeue(out var position))
        {
            foreach (var direction in new[] { Direction.North, Direction.East, Direction.South, Direction.West })
            {
                var next = position.Step(direction);
                if (tiles[next] == Tile.Floor && seen.Add(next))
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

    /// <summary>
    /// The corridor networks actually carved: floor tiles outside every room, grouped by 8-way flood fill (the way
    /// creatures move) that stops at room floor. For each network, the ids of the rooms whose floor it touches.
    /// </summary>
    public static List<SortedSet<int>> CorridorNetworks(FloorMap floor)
    {
        var roomAt = new Dictionary<Position, int>();
        foreach (var room in floor.Rooms.Rooms)
        {
            for (var y = room.Bounds.Y; y < room.Bounds.Bottom; y++)
            {
                for (var x = room.Bounds.X; x < room.Bounds.Right; x++)
                {
                    roomAt[new Position(x, y)] = room.Id;
                }
            }
        }

        int? RoomAt(Position position) => roomAt.TryGetValue(position, out var id) ? id : null;
        bool IsCorridor(Position position) => floor.Tiles[position] == Tile.Floor && RoomAt(position) is null;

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
                        if (RoomAt(next) is { } room && floor.Tiles[next] == Tile.Floor)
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

    /// <summary>The floor tiles in a room's wall ring: its openings.</summary>
    public static List<Position> Openings(TileMap tiles, Room room)
    {
        var bounds = room.Bounds;
        var openings = new List<Position>();
        for (var y = bounds.Y - 1; y <= bounds.Bottom; y++)
        {
            for (var x = bounds.X - 1; x <= bounds.Right; x++)
            {
                var position = new Position(x, y);
                if (!bounds.Contains(position) && tiles[position] == Tile.Floor)
                {
                    openings.Add(position);
                }
            }
        }

        return openings;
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
