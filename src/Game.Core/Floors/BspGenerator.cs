namespace Game.Core;

/// <summary>
/// Binary space partitioning: split the map recursively, put a room in each leaf, and join the two halves of
/// every split with one corridor between rooms whose leaves touch. The result is a tree (design section 7).
/// </summary>
/// <remarks>
/// Each room sits at least two tiles inside its leaf, so the leaf's outer ring is free of walls. Every corridor
/// runs only through the leaves of the two rooms it joins, crossing their shared border, so it never cuts
/// through a third room.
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

    public RoomLayout Build(GameRandom random)
    {
        var layout = new RoomLayout(MapWidth, MapHeight);
        var root = Split(new TileRect(1, 1, MapWidth - 2, MapHeight - 2), random);

        foreach (var leaf in root.Leaves())
        {
            var room = PlaceRoom(layout.Rooms.Count, leaf.Area, random);
            layout.Rooms.Add(room);
            layout.Carve(room.Bounds);
        }

        JoinSplits(root, layout, random);

        for (var a = 0; a < layout.Rooms.Count; a++)
        {
            for (var b = a + 1; b < layout.Rooms.Count; b++)
            {
                var edge = new RoomEdge(a, b);
                if (Touch(layout.Rooms[a].Area, layout.Rooms[b].Area) && !layout.Edges.Contains(edge))
                {
                    layout.LoopCandidates.Add(edge);
                }
            }
        }

        return layout;
    }

    public void Join(RoomLayout layout, RoomEdge edge, GameRandom random)
    {
        var (a, b) = (layout.Rooms[edge.A], layout.Rooms[edge.B]);
        if (a.Area.Right == b.Area.X || b.Area.Right == a.Area.X)
        {
            JoinSideBySide(layout, a.Area.Right == b.Area.X ? (a, b) : (b, a), random);
        }
        else if (a.Area.Bottom == b.Area.Y || b.Area.Bottom == a.Area.Y)
        {
            JoinStacked(layout, a.Area.Bottom == b.Area.Y ? (a, b) : (b, a), random);
        }
        else
        {
            throw new InvalidOperationException($"Rooms {edge.A} and {edge.B} are not adjacent.");
        }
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
    private void JoinSplits(Node node, RoomLayout layout, GameRandom random)
    {
        if (node.First is not { } first || node.Second is not { } second)
        {
            return;
        }

        JoinSplits(first, layout, random);
        JoinSplits(second, layout, random);

        var firstIds = RoomIds(first, layout);
        var secondIds = RoomIds(second, layout);
        var touching = (
            from a in firstIds
            from b in secondIds
            where Touch(layout.Rooms[a].Area, layout.Rooms[b].Area)
            select new RoomEdge(Math.Min(a, b), Math.Max(a, b))).ToList();

        // The two halves share the whole split line, so some pair of their leaves always touches.
        var edge = touching[random.NextInt(0, touching.Count)];
        layout.Edges.Add(edge);
        Join(layout, edge, random);
    }

    private static List<int> RoomIds(Node node, RoomLayout layout)
    {
        var areas = node.Leaves().Select(leaf => leaf.Area).ToList();
        return layout.Rooms.Where(room => areas.Contains(room.Area)).Select(room => room.Id).ToList();
    }

    /// <summary>Joins <paramref name="pair"/>.Left, whose leaf's right side touches the left side of <paramref name="pair"/>.Right's leaf.</summary>
    private static void JoinSideBySide(RoomLayout layout, (Room Left, Room Right) pair, GameRandom random)
    {
        var (left, right) = pair;
        var row = PickCrossing(left.Area.Y, left.Area.Bottom, right.Area.Y, right.Area.Bottom, left.Bounds.Y, left.Bounds.Bottom, right.Bounds.Y, right.Bounds.Bottom, random);
        var start = Centre(left.Bounds);
        var end = Centre(right.Bounds);
        layout.CarveLine(start, start with { Y = row });
        layout.CarveLine(start with { Y = row }, end with { Y = row });
        layout.CarveLine(end with { Y = row }, end);
    }

    /// <summary>Joins <paramref name="pair"/>.Top, whose leaf's bottom touches the top of <paramref name="pair"/>.Bottom's leaf.</summary>
    private static void JoinStacked(RoomLayout layout, (Room Top, Room Bottom) pair, GameRandom random)
    {
        var (top, bottom) = pair;
        var column = PickCrossing(top.Area.X, top.Area.Right, bottom.Area.X, bottom.Area.Right, top.Bounds.X, top.Bounds.Right, bottom.Bounds.X, bottom.Bounds.Right, random);
        var start = Centre(top.Bounds);
        var end = Centre(bottom.Bounds);
        layout.CarveLine(start, start with { X = column });
        layout.CarveLine(start with { X = column }, end with { X = column });
        layout.CarveLine(end with { X = column }, end);
    }

    /// <summary>
    /// Where a corridor crosses the border between two leaves, as a row (or column) both leaves span. Where the
    /// rooms themselves overlap along the border, the crossing is in that overlap, so the corridor runs straight.
    /// </summary>
    private static int PickCrossing(
        int leafStart1, int leafEnd1, int leafStart2, int leafEnd2,
        int roomStart1, int roomEnd1, int roomStart2, int roomEnd2,
        GameRandom random)
    {
        var roomStart = Math.Max(roomStart1, roomStart2);
        var roomEnd = Math.Min(roomEnd1, roomEnd2);
        return roomStart < roomEnd
            ? random.NextInt(roomStart, roomEnd)
            : random.NextInt(Math.Max(leafStart1, leafStart2), Math.Min(leafEnd1, leafEnd2));
    }

    private static Position Centre(TileRect rect) => new(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);

    /// <summary>Whether two leaves share a stretch of border at least one tile long.</summary>
    private static bool Touch(TileRect a, TileRect b)
    {
        var sideBySide = (a.Right == b.X || b.Right == a.X) && Math.Min(a.Bottom, b.Bottom) > Math.Max(a.Y, b.Y);
        var stacked = (a.Bottom == b.Y || b.Bottom == a.Y) && Math.Min(a.Right, b.Right) > Math.Max(a.X, b.X);
        return sideBySide || stacked;
    }

    /// <summary>A node of the split tree: a leaf when it has no children.</summary>
    private sealed record Node(TileRect Area, Node? First, Node? Second)
    {
        public IEnumerable<Node> Leaves() =>
            First is null || Second is null ? [this] : First.Leaves().Concat(Second.Leaves());
    }
}
