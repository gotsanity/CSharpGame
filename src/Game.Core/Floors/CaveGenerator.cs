using static Game.Core.FloorGeometry;

namespace Game.Core;

/// <summary>
/// Cellular-automata caves (design section 7): fill the rock about 45% at random, smooth it 5 times, flood-fill the
/// open regions and keep the ones worth keeping, then tunnel between them.
/// </summary>
/// <remarks>
/// <para>
/// The room graph must match the tiles exactly (rooms are what later steps give roles to), so the caves are grown
/// in zones: the map is cut into a jittered grid of zones, and the automaton runs over all of them at once but
/// treats the two-tile seam between neighbouring zones as solid rock. In each zone the flood fill keeps the largest
/// open region as that zone's chamber and fills the rest back in; a zone whose largest region is too small to be
/// worth keeping fails the layout, which is generated again. The chambers are the rooms, and every edge of the room
/// graph is a narrow tunnel dug through the seam between two chambers in touching zones.
/// </para>
/// <para>
/// Tunnels follow the same rules as BSP corridors (<see cref="RoomLayout.CanCarveCorridor"/>): a tunnel leaves a
/// chamber through one doorway, a rock tile next to the chamber, then keeps clear of every chamber's surrounding
/// rock and of every other tunnel until it enters the other chamber through its doorway. So each tunnel joins
/// exactly its two chambers. Each tunnel is dug the cheapest way, every rock tile having a random dig cost drawn
/// once per layout, so tunnels wander rather than run straight. The tunnels first join the chambers in a spanning tree; the shared step then adds
/// loops between other touching zones, except to three of the tree's dead ends, which are kept as dead ends so a
/// floor always has one besides the start and the stairs.
/// </para>
/// <para>
/// Rubble, which is difficult terrain, is strewn on chamber floor outside each chamber's bounds (its largest
/// rectangle of clear floor), so the start, the stairs and anything placed in a room's bounds stand on clear floor.
/// </para>
/// </remarks>
internal sealed class CaveGenerator : IRoomGenerator
{
    public const int MapWidth = 80;
    public const int MapHeight = 40;

    /// <summary>The chance, in percent, that a tile of a zone starts as rock.</summary>
    public const int FillPercent = 45;

    public const int SmoothingPasses = 5;

    /// <summary>The fewest tiles an open region needs to be worth keeping as a chamber.</summary>
    private const int MinChamberTiles = 30;

    /// <summary>
    /// How many dead-end chambers of the spanning tree are kept as dead ends, never given a loop. The start and the
    /// stairs take at most two, so at least one is left for a safe area, which needs a dead end of its own (#9).
    /// </summary>
    private const int Pockets = 3;

    /// <summary>One in this many chamber tiles outside the chamber's bounds is rubble.</summary>
    private const int RubbleOneIn = 8;

    /// <summary>A tunnel step through rock costs from 1 up to this, drawn per tile, so tunnels wander.</summary>
    public const int MaxDigCost = 9;

    public RoomLayout? Build(GameRandom random)
    {
        var zones = Zones(random);
        var open = Smooth(Fill(zones, random), Growable(zones));

        var layout = new CaveLayout(random);

        var chambers = new List<List<Position>>();
        foreach (var zone in zones)
        {
            var chamber = LargestRegion(open, Interior(zone));
            if (chamber.Count < MinChamberTiles)
            {
                return null;
            }

            var room = new Room(chambers.Count, LargestRectangle(chamber, Interior(zone)), zone);
            layout.AddCaveChamber(room, chamber);
            chambers.Add(chamber);
        }

        if (!JoinInTree(layout, random))
        {
            return null;
        }

        var leaves = Enumerable.Range(0, layout.Rooms.Count)
            .Where(id => layout.Edges.Count(edge => edge.A == id || edge.B == id) == 1)
            .ToList();
        if (leaves.Count < Pockets)
        {
            return null;
        }

        Shuffle(leaves, random);
        layout.Pockets.UnionWith(leaves.Take(Pockets));

        for (var a = 0; a < layout.Rooms.Count; a++)
        {
            for (var b = a + 1; b < layout.Rooms.Count; b++)
            {
                var pair = new RoomPair(a, b);
                if (Touch(zones[a], zones[b]) && !layout.Edges.Exists(edge => edge.Pair == pair))
                {
                    layout.LoopCandidates.Add(pair);
                }
            }
        }

        // Caves have loops: a layout with no room for one that keeps clear of the pockets is laid out again. While
        // no loop is carved, the first loop tried that fits is carved, so the shared step is sure to add one.
        if (!layout.LoopCandidates.Exists(pair =>
            !layout.Pockets.Contains(pair.A) && !layout.Pockets.Contains(pair.B) && FindTunnel(layout, pair) is not null))
        {
            return null;
        }

        return StrewRubble(layout, chambers, random) ? layout : null;
    }

    public RoomEdge? Join(RoomLayout layout, RoomPair pair, GameRandom random)
    {
        if (layout is not CaveLayout cave)
        {
            throw new ArgumentException("Caves join only the layouts they build.", nameof(layout));
        }

        var (a, b) = (cave.Rooms[pair.A], cave.Rooms[pair.B]);
        if (!Touch(a.Area, b.Area))
        {
            throw new InvalidOperationException($"Chambers {pair} are not in touching zones.");
        }

        if (cave.Pockets.Contains(a.Id) || cave.Pockets.Contains(b.Id) || FindTunnel(cave, pair) is not { } tiles)
        {
            return null;
        }

        cave.CarveCorridor(tiles);
        return new RoomEdge(a.Id, b.Id, tiles[^1], tiles[0]);
    }

    /// <summary>
    /// The cheapest tunnel that fits between two chambers, from B's doorway back to A's, or null if none fits. Each
    /// tile dug costs the layout's dig cost for it, so tunnels wander rather than run dead straight. Nothing is
    /// carved.
    /// </summary>
    private static List<Position>? FindTunnel(CaveLayout layout, RoomPair pair)
    {
        var (a, b) = (layout.Rooms[pair.A], layout.Rooms[pair.B]);

        // A tunnel stays within the two zones it joins.
        bool Within(Position position) => a.Area.Contains(position) || b.Area.Contains(position);

        // Dijkstra from every usable doorway of chamber A. Each entry carries the order it was queued in, so equal
        // costs come out first in, first out, and the search is the same on every run (ADR-0003).
        var cost = new Dictionary<Position, int>();
        var cameFrom = new Dictionary<Position, Position?>();
        var frontier = new PriorityQueue<Position, (int Cost, int Order)>();
        var queued = 0;
        for (var y = a.Area.Y; y < a.Area.Bottom; y++)
        {
            for (var x = a.Area.X; x < a.Area.Right; x++)
            {
                var doorway = new Position(x, y);
                if (layout.IsDoorway(doorway, a.Id))
                {
                    cost[doorway] = layout.DigCost(doorway);
                    cameFrom[doorway] = null;
                    frontier.Enqueue(doorway, (cost[doorway], queued++));
                }
            }
        }

        while (frontier.TryDequeue(out var position, out var priority))
        {
            if (priority.Cost > cost[position])
            {
                continue;
            }

            if (layout.IsDoorway(position, b.Id))
            {
                // Walk back to A's doorway: B's doorway first, A's last.
                var tiles = new List<Position>();
                for (Position? at = position; at is { } step; at = cameFrom[step])
                {
                    tiles.Add(step);
                }

                return tiles;
            }

            foreach (var direction in OrthogonalSteps)
            {
                var next = position.Step(direction);
                if (!Within(next) || !(layout.CanCarveCorridor(next) || layout.IsDoorway(next, b.Id)))
                {
                    continue;
                }

                var reached = priority.Cost + layout.DigCost(next);
                if (!cost.TryGetValue(next, out var known) || reached < known)
                {
                    cost[next] = reached;
                    cameFrom[next] = position;
                    frontier.Enqueue(next, (reached, queued++));
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Cuts the map inside its outer wall into a grid of zones: 3 or 4 columns of jittered width, each cut into 2
    /// or 3 zones of jittered height. Zones are listed column by column, top to bottom.
    /// </summary>
    private static List<TileRect> Zones(GameRandom random)
    {
        var (left, top, width, height) = (1, 1, MapWidth - 2, MapHeight - 2);
        var zones = new List<TileRect>();
        var columns = Cuts(left, width, random.NextInt(3, 5), jitter: 3, random);
        for (var c = 0; c + 1 < columns.Count; c++)
        {
            var rows = Cuts(top, height, random.NextInt(2, 4), jitter: 2, random);
            for (var r = 0; r + 1 < rows.Count; r++)
            {
                zones.Add(new TileRect(columns[c], rows[r], columns[c + 1] - columns[c], rows[r + 1] - rows[r]));
            }
        }

        return zones;
    }

    /// <summary>The edges of <paramref name="parts"/> near-equal parts of a span, inner edges moved by up to <paramref name="jitter"/>.</summary>
    private static List<int> Cuts(int start, int length, int parts, int jitter, GameRandom random)
    {
        var cuts = new List<int> { start };
        for (var i = 1; i < parts; i++)
        {
            cuts.Add(start + length * i / parts + random.NextInt(-jitter, jitter + 1));
        }

        cuts.Add(start + length);
        return cuts;
    }

    /// <summary>Where a zone's cave may grow: one tile in from each side, so neighbouring zones' caves never meet.</summary>
    private static TileRect Interior(TileRect zone) => new(zone.X + 1, zone.Y + 1, zone.Width - 2, zone.Height - 2);

    /// <summary>The initial fill: each tile of each zone's interior is rock with a chance of <see cref="FillPercent"/>%.</summary>
    private static bool[] Fill(List<TileRect> zones, GameRandom random)
    {
        var open = new bool[MapWidth * MapHeight];
        foreach (var zone in zones)
        {
            var interior = Interior(zone);
            for (var y = interior.Y; y < interior.Bottom; y++)
            {
                for (var x = interior.X; x < interior.Right; x++)
                {
                    open[y * MapWidth + x] = random.NextInt(0, 100) >= FillPercent;
                }
            }
        }

        return open;
    }

    /// <summary>The tiles a cave may grow on: every zone's interior. Seams and the outer wall are always rock.</summary>
    private static bool[] Growable(List<TileRect> zones)
    {
        var growable = new bool[MapWidth * MapHeight];
        foreach (var interior in zones.Select(Interior))
        {
            for (var y = interior.Y; y < interior.Bottom; y++)
            {
                for (var x = interior.X; x < interior.Right; x++)
                {
                    growable[y * MapWidth + x] = true;
                }
            }
        }

        return growable;
    }

    /// <summary>
    /// The smoothing passes, each over every growable tile at once: a tile becomes rock with 5 or more rock
    /// neighbours, stays rock with 4, and is open otherwise.
    /// </summary>
    private static bool[] Smooth(bool[] initial, bool[] growable)
    {
        var open = initial;
        for (var pass = 0; pass < SmoothingPasses; pass++)
        {
            var next = new bool[open.Length];
            for (var y = 1; y < MapHeight - 1; y++)
            {
                for (var x = 1; x < MapWidth - 1; x++)
                {
                    var rock = 0;
                    for (var dy = -1; dy <= 1; dy++)
                    {
                        for (var dx = -1; dx <= 1; dx++)
                        {
                            if ((dx != 0 || dy != 0) && !open[(y + dy) * MapWidth + x + dx])
                            {
                                rock++;
                            }
                        }
                    }

                    var index = y * MapWidth + x;
                    next[index] = growable[index] && (open[index] ? rock < 5 : rock < 4);
                }
            }

            open = next;
        }

        return open;
    }

    /// <summary>The largest 4-connected open region inside <paramref name="area"/>; on a tie, the first found in reading order.</summary>
    private static List<Position> LargestRegion(bool[] open, TileRect area)
    {
        var seen = new bool[open.Length];
        var largest = new List<Position>();
        for (var y = area.Y; y < area.Bottom; y++)
        {
            for (var x = area.X; x < area.Right; x++)
            {
                if (!open[y * MapWidth + x] || seen[y * MapWidth + x])
                {
                    continue;
                }

                var region = new List<Position>();
                var frontier = new Queue<Position>([new Position(x, y)]);
                seen[y * MapWidth + x] = true;
                while (frontier.TryDequeue(out var position))
                {
                    region.Add(position);
                    foreach (var direction in OrthogonalSteps)
                    {
                        var next = position.Step(direction);
                        if (area.Contains(next) && open[Index(next)] && !seen[Index(next)])
                        {
                            seen[Index(next)] = true;
                            frontier.Enqueue(next);
                        }
                    }
                }

                if (region.Count > largest.Count)
                {
                    largest = region;
                }
            }
        }

        return largest;
    }

    /// <summary>The largest rectangle of the chamber's floor; on a tie, the first found scanning down then across.</summary>
    private static TileRect LargestRectangle(List<Position> chamber, TileRect area)
    {
        var inside = new bool[area.Width * area.Height];
        foreach (var position in chamber)
        {
            inside[(position.Y - area.Y) * area.Width + position.X - area.X] = true;
        }

        // For each row, the run of chamber tiles ending there in each column; then every rectangle resting on it.
        var heights = new int[area.Width];
        var best = new TileRect(chamber[0].X, chamber[0].Y, 1, 1);
        for (var row = 0; row < area.Height; row++)
        {
            for (var column = 0; column < area.Width; column++)
            {
                heights[column] = inside[row * area.Width + column] ? heights[column] + 1 : 0;
            }

            for (var first = 0; first < area.Width; first++)
            {
                var height = int.MaxValue;
                for (var last = first; last < area.Width && heights[last] > 0; last++)
                {
                    height = Math.Min(height, heights[last]);
                    var width = last - first + 1;
                    if (width * height > best.Width * best.Height)
                    {
                        best = new TileRect(area.X + first, area.Y + row - height + 1, width, height);
                    }
                }
            }
        }

        return best;
    }

    /// <summary>Joins the chambers in a spanning tree of tunnels between touching zones, trying pairs in a random order.</summary>
    /// <returns>False if some chambers could not be reached.</returns>
    private bool JoinInTree(CaveLayout layout, GameRandom random)
    {
        var count = layout.Rooms.Count;
        var pairs = new List<RoomPair>();
        for (var a = 0; a < count; a++)
        {
            for (var b = a + 1; b < count; b++)
            {
                if (Touch(layout.Rooms[a].Area, layout.Rooms[b].Area))
                {
                    pairs.Add(new RoomPair(a, b));
                }
            }
        }

        Shuffle(pairs, random);
        var group = Enumerable.Range(0, count).ToArray();
        int Find(int room) => group[room] == room ? room : group[room] = Find(group[room]);

        var joined = 1;
        foreach (var pair in pairs)
        {
            if (Find(pair.A) == Find(pair.B) || Join(layout, pair, random) is not { } edge)
            {
                continue;
            }

            layout.Edges.Add(edge);
            group[Find(pair.A)] = Find(pair.B);
            joined++;
        }

        return joined == count;
    }

    /// <summary>Strews rubble on chamber floor outside each chamber's bounds. False if there was nowhere to put any.</summary>
    private static bool StrewRubble(RoomLayout layout, List<List<Position>> chambers, GameRandom random)
    {
        var strewn = 0;
        var candidates = new List<Position>();
        for (var id = 0; id < chambers.Count; id++)
        {
            var bounds = layout.Rooms[id].Bounds;
            foreach (var position in chambers[id])
            {
                if (bounds.Contains(position))
                {
                    continue;
                }

                candidates.Add(position);
                if (random.NextInt(0, RubbleOneIn) == 0)
                {
                    layout.PlaceRubble(position);
                    strewn++;
                }
            }
        }

        if (strewn == 0 && candidates.Count > 0)
        {
            layout.PlaceRubble(candidates[random.NextInt(0, candidates.Count)]);
            strewn++;
        }

        return strewn > 0;
    }

    private static int Index(Position position) => position.Y * MapWidth + position.X;
}

/// <summary>
/// A cave in progress: a room layout whose rooms are chambers, which also knows, tile by tile, which chamber each
/// floor tile and each tile of surrounding rock belongs to, which chambers are kept as dead ends, and what digging
/// each tile costs.
/// </summary>
internal sealed class CaveLayout : RoomLayout
{
    private const int NoChamber = -1;

    private readonly int[] _chamberOf;
    private readonly int[] _rockOf;
    private readonly int[] _digCost;

    /// <summary>A layout of the cave generator's size, with a dig cost drawn for every tile in reading order.</summary>
    public CaveLayout(GameRandom random)
        : base(CaveGenerator.MapWidth, CaveGenerator.MapHeight)
    {
        _chamberOf = new int[Width * Height];
        _rockOf = new int[Width * Height];
        Array.Fill(_chamberOf, NoChamber);
        Array.Fill(_rockOf, NoChamber);
        _digCost = new int[Width * Height];
        for (var i = 0; i < _digCost.Length; i++)
        {
            _digCost[i] = random.NextInt(1, CaveGenerator.MaxDigCost + 1);
        }
    }

    /// <summary>The chambers kept as dead ends once the spanning tree is built: no loop may join them.</summary>
    public HashSet<int> Pockets { get; } = [];

    /// <summary>Adds a chamber, and records its floor and the rock around it, diagonals included, as its own.</summary>
    public void AddCaveChamber(Room room, IReadOnlyCollection<Position> floor)
    {
        base.AddChamber(room, floor);
        foreach (var position in floor)
        {
            _chamberOf[Index(position)] = room.Id;
        }

        foreach (var position in floor)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    var near = Index(new Position(position.X + dx, position.Y + dy));
                    if (_chamberOf[near] == NoChamber)
                    {
                        _rockOf[near] = room.Id;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Whether a tunnel may enter <paramref name="chamber"/> at <paramref name="position"/>: rock next to that
    /// chamber alone, beside one of its floor tiles, and clear of every tunnel.
    /// </summary>
    public bool IsDoorway(Position position, int chamber) =>
        _rockOf[Index(position)] == chamber
        && IsClearOfCorridors(position)
        && OrthogonalSteps.Any(direction => _chamberOf[Index(position.Step(direction))] == chamber);

    /// <summary>What digging a tunnel through <paramref name="position"/> costs.</summary>
    public int DigCost(Position position) => _digCost[Index(position)];

    private int Index(Position position) => position.Y * Width + position.X;
}
