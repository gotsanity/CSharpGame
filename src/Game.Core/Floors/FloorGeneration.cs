namespace Game.Core;

/// <summary>The floor generation seam: a seed, a floor number and a generator type in, a floor map out.</summary>
/// <remarks>
/// Room-based generators lay out a spanning tree of rooms; the shared steps here then add loops, place the start
/// and the stairs, and check the stairs can be reached, generating again from the same random sequence if not
/// (design section 7). Everything is a pure function of the arguments (ADR-0003).
/// </remarks>
public static class FloorGeneration
{
    /// <summary>The share of the non-tree edges between adjacent rooms that are added back as loops.</summary>
    public const int LoopPercent = 15;

    private const int MaxAttempts = 100;

    public static FloorMap Generate(ulong seed, int floorNumber, GeneratorType generator)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(floorNumber, 1);
        IRoomGenerator rooms = generator switch
        {
            GeneratorType.Bsp => new BspGenerator(),
            _ => throw new ArgumentOutOfRangeException(nameof(generator), generator, "Not a generator type."),
        };

        var random = new GameRandom(seed);
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var layout = rooms.Build(random);
            if (layout.Rooms.Count < 2)
            {
                continue;
            }

            AddLoops(layout, rooms, random);
            var (startRoom, stairsRoom) = FarthestApart(layout, random);
            var start = AnyTileIn(layout.Rooms[startRoom].Bounds, random);
            var stairs = AnyTileIn(layout.Rooms[stairsRoom].Bounds, random);
            var tiles = layout.ToTileMap();
            if (!Reachable(tiles, start, stairs))
            {
                continue;
            }

            var graph = new RoomGraph(new ValueList<Room>(layout.Rooms), new ValueList<RoomEdge>(layout.Edges));
            return new FloorMap(floorNumber, generator, tiles, graph, startRoom, stairsRoom, start, stairs);
        }

        throw new InvalidOperationException($"No valid floor in {MaxAttempts} attempts from seed {seed}.");
    }

    /// <summary>How many of <paramref name="candidates"/> non-tree edges become loops: about 15%, and at least one if any exist.</summary>
    public static int LoopCount(int candidates) =>
        candidates == 0 ? 0 : Math.Max(1, (candidates * LoopPercent + 50) / 100);

    /// <summary>
    /// Adds loops one at a time, each time joining the adjacent pair of rooms that are currently farthest apart in
    /// the room graph: the edge that most shortens the longest detour. Ties go to a random one of them.
    /// </summary>
    private static void AddLoops(RoomLayout layout, IRoomGenerator rooms, GameRandom random)
    {
        var candidates = new List<RoomEdge>(layout.LoopCandidates);
        Shuffle(candidates, random);
        var count = LoopCount(candidates.Count);
        for (var i = 0; i < count; i++)
        {
            var distances = AllDistances(layout);
            var best = 0;
            for (var c = 1; c < candidates.Count; c++)
            {
                if (distances[candidates[c].A][candidates[c].B] > distances[candidates[best].A][candidates[best].B])
                {
                    best = c;
                }
            }

            var edge = candidates[best];
            candidates.RemoveAt(best);
            layout.Edges.Add(edge);
            rooms.Join(layout, edge, random);
        }

        layout.LoopCandidates.Clear();
        layout.LoopCandidates.AddRange(candidates);
    }

    /// <summary>A pair of rooms at the greatest room-graph distance; a random one of them if several tie, either way round.</summary>
    private static (int Start, int Stairs) FarthestApart(RoomLayout layout, GameRandom random)
    {
        var distances = AllDistances(layout);
        var farthest = new List<(int, int)>();
        var longest = -1;
        for (var a = 0; a < layout.Rooms.Count; a++)
        {
            for (var b = a + 1; b < layout.Rooms.Count; b++)
            {
                if (distances[a][b] > longest)
                {
                    longest = distances[a][b];
                    farthest.Clear();
                }

                if (distances[a][b] == longest)
                {
                    farthest.Add((a, b));
                }
            }
        }

        var (first, second) = farthest[random.NextInt(0, farthest.Count)];
        return random.NextInt(0, 2) == 0 ? (first, second) : (second, first);
    }

    /// <summary>Room-graph distances between every pair of rooms, by breadth-first search; unreachable is int.MaxValue.</summary>
    private static int[][] AllDistances(RoomLayout layout)
    {
        var count = layout.Rooms.Count;
        var neighbours = new List<int>[count];
        for (var i = 0; i < count; i++)
        {
            neighbours[i] = [];
        }

        foreach (var edge in layout.Edges)
        {
            neighbours[edge.A].Add(edge.B);
            neighbours[edge.B].Add(edge.A);
        }

        var all = new int[count][];
        for (var from = 0; from < count; from++)
        {
            var distances = new int[count];
            Array.Fill(distances, int.MaxValue);
            distances[from] = 0;
            var frontier = new Queue<int>([from]);
            while (frontier.TryDequeue(out var room))
            {
                foreach (var next in neighbours[room])
                {
                    if (distances[next] == int.MaxValue)
                    {
                        distances[next] = distances[room] + 1;
                        frontier.Enqueue(next);
                    }
                }
            }

            all[from] = distances;
        }

        return all;
    }

    /// <summary>Whether <paramref name="to"/> can be reached from <paramref name="from"/> over floor tiles by orthogonal steps.</summary>
    private static bool Reachable(TileMap tiles, Position from, Position to)
    {
        var seen = new bool[tiles.Width * tiles.Height];
        var frontier = new Queue<Position>([from]);
        seen[from.Y * tiles.Width + from.X] = true;
        while (frontier.TryDequeue(out var position))
        {
            if (position == to)
            {
                return true;
            }

            foreach (var direction in (ReadOnlySpan<Direction>)[Direction.North, Direction.East, Direction.South, Direction.West])
            {
                var next = position.Step(direction);
                if (tiles[next] == Tile.Floor && !seen[next.Y * tiles.Width + next.X])
                {
                    seen[next.Y * tiles.Width + next.X] = true;
                    frontier.Enqueue(next);
                }
            }
        }

        return false;
    }

    private static Position AnyTileIn(TileRect rect, GameRandom random) =>
        new(random.NextInt(rect.X, rect.Right), random.NextInt(rect.Y, rect.Bottom));

    private static void Shuffle<T>(List<T> items, GameRandom random)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = random.NextInt(0, i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
