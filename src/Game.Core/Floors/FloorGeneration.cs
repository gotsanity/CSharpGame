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

    /// <summary>
    /// Generates a floor, with a safe area if <paramref name="safeArea"/> (a floor with no room that can hold one is
    /// generated again). Whether a floor has one is the run's schedule (<see cref="Floors.HasSafeArea"/>).
    /// </summary>
    public static FloorMap Generate(ulong seed, int floorNumber, GeneratorType generator, bool safeArea = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(floorNumber, 1);
        IRoomGenerator rooms = generator switch
        {
            GeneratorType.Bsp => new BspGenerator(),
            GeneratorType.Mst => new MstGenerator(),
            GeneratorType.Cave => new CaveGenerator(),
            _ => throw new ArgumentOutOfRangeException(nameof(generator), generator, "Not a generator type."),
        };

        var random = new GameRandom(seed);
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            if (rooms.Build(random) is not { Rooms.Count: >= 2 } layout)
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
            var request = new SpecialRooms.Layout(graph, floorNumber, startRoom, stairsRoom, start, stairs, safeArea);
            if (SpecialRooms.Assign(request, random) is not { } plan)
            {
                continue;
            }

            return new FloorMap(floorNumber, generator, tiles, graph, startRoom, stairsRoom, start, stairs)
            {
                Roles = plan.Roles,
                Doors = plan.Doors,
                Keys = plan.Keys,
            };
        }

        throw new InvalidOperationException($"No valid floor in {MaxAttempts} attempts from seed {seed}.");
    }

    /// <summary>How many of <paramref name="candidates"/> non-tree edges become loops: about 15%, and at least one if any exist.</summary>
    public static int LoopCount(int candidates) =>
        candidates == 0 ? 0 : Math.Max(1, (candidates * LoopPercent + 50) / 100);

    /// <summary>
    /// Chooses up to <paramref name="count"/> loops from <paramref name="candidates"/>, one at a time, each time
    /// taking the candidate whose rooms are currently farthest apart in the room graph: the edge that most shortens
    /// the longest detour. Ties go to the earliest candidate.
    /// </summary>
    /// <param name="roomCount">How many rooms there are; ids run from 0.</param>
    /// <param name="joined">The pairs already joined, such as the spanning tree.</param>
    /// <param name="candidates">The pairs that could be joined.</param>
    /// <param name="count">How many loops to add.</param>
    /// <returns>The chosen pairs, in the order chosen.</returns>
    public static IReadOnlyList<RoomPair> ChooseLoops(
        int roomCount, IEnumerable<RoomPair> joined, IReadOnlyList<RoomPair> candidates, int count) =>
        ChooseLoops(roomCount, joined, candidates, count, tryJoin: _ => true);

    /// <summary>
    /// As the public overload, but each choice must also be joined by <paramref name="tryJoin"/>; a candidate with
    /// no room for a corridor is dropped and the next best is tried.
    /// </summary>
    private static List<RoomPair> ChooseLoops(
        int roomCount, IEnumerable<RoomPair> joined, IReadOnlyList<RoomPair> candidates, int count, Func<RoomPair, bool> tryJoin)
    {
        var edges = joined.ToList();
        var remaining = candidates.ToList();
        var chosen = new List<RoomPair>();
        while (chosen.Count < count && remaining.Count > 0)
        {
            var distances = AllDistances(roomCount, edges);
            var best = 0;
            for (var c = 1; c < remaining.Count; c++)
            {
                if (distances[remaining[c].A][remaining[c].B] > distances[remaining[best].A][remaining[best].B])
                {
                    best = c;
                }
            }

            var pair = remaining[best];
            remaining.RemoveAt(best);
            if (tryJoin(pair))
            {
                edges.Add(pair);
                chosen.Add(pair);
            }
        }

        return chosen;
    }

    /// <summary>Adds about 15% of the loop candidates as loops (<see cref="ChooseLoops(int, IEnumerable{RoomPair}, IReadOnlyList{RoomPair}, int)"/>), carving each.</summary>
    private static void AddLoops(RoomLayout layout, IRoomGenerator rooms, GameRandom random)
    {
        // Shuffled, so ties between equally long detours go to a random one.
        var candidates = new List<RoomPair>(layout.LoopCandidates);
        Shuffle(candidates, random);
        var chosen = ChooseLoops(
            layout.Rooms.Count,
            layout.Edges.Select(edge => edge.Pair),
            candidates,
            LoopCount(candidates.Count),
            tryJoin: pair =>
            {
                if (rooms.Join(layout, pair, random) is not { } edge)
                {
                    return false;
                }

                layout.Edges.Add(edge);
                return true;
            });

        layout.LoopCandidates.RemoveAll(chosen.Contains);
    }

    /// <summary>A pair of rooms at the greatest room-graph distance; a random one of them if several tie, either way round.</summary>
    private static (int Start, int Stairs) FarthestApart(RoomLayout layout, GameRandom random)
    {
        var distances = AllDistances(layout.Rooms.Count, layout.Edges.Select(edge => edge.Pair));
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
    private static int[][] AllDistances(int count, IEnumerable<RoomPair> edges)
    {
        var neighbours = new List<int>[count];
        for (var i = 0; i < count; i++)
        {
            neighbours[i] = [];
        }

        foreach (var edge in edges)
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

    /// <summary>Whether <paramref name="to"/> can be reached from <paramref name="from"/> over walkable tiles by orthogonal steps.</summary>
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
                if (tiles[next].IsWalkable() && !seen[next.Y * tiles.Width + next.X])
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
