namespace Game.Core;

/// <summary>The special role a room plays on its floor (design section 7). Every room has exactly one; most have none.</summary>
public enum RoomRole
{
    None,

    /// <summary>A dead-end room behind a locked door; its key lies elsewhere on the floor.</summary>
    Vault,

    /// <summary>A chokepoint room: the room graph falls apart without it. Its traps come with #30.</summary>
    Trap,

    /// <summary>The monster lair: the room farthest from the start, other than the stairs room.</summary>
    Lair,

    /// <summary>A warded shrine in a single-entrance room off every path from the start to the stairs.</summary>
    SafeArea,

    /// <summary>Where floor 10 ends: the room farthest from the start.</summary>
    BossArena,
}

/// <summary>Whether a door lets creatures and sight through.</summary>
public enum DoorState
{
    Open,
    Closed,

    /// <summary>Closed, and opened only by a creature holding its key.</summary>
    Locked,
}

/// <summary>A door in a doorway, and whether it is open, closed or locked.</summary>
public readonly record struct Door(Position At, DoorState State);

/// <summary>A key lying on the floor at <paramref name="At"/>, which unlocks the door at <paramref name="Door"/>.</summary>
public readonly record struct KeyPlacement(Position At, Position Door);

/// <summary>
/// Assigns special roles to the rooms of a floor from its room graph alone, so it works for any generator, and
/// fits the floor with doors and keys (design section 7).
/// </summary>
/// <remarks>
/// A room gets at most one role. They are given in this order, and each later role skips the rooms already taken,
/// the start room and the stairs room:
/// <list type="number">
/// <item>Boss arena, on the last floor only: the stairs room, which is farthest from the start.</item>
/// <item>Lair: the room farthest from the start; ties go to the lowest room id.</item>
/// <item>Safe area, when the floor's schedule wants one: a dead-end room (one corridor), which no path from the
/// start to the stairs can pass through. Of those, the one farthest from the stairs room; ties to the lowest id.</item>
/// <item>Vaults: each remaining dead-end room, in id order, with an even chance, at most <see cref="MaxVaults"/>.</item>
/// <item>Trap rooms: each remaining chokepoint (articulation point of the room graph), in id order, with an even
/// chance, at most <see cref="MaxTraps"/>.</item>
/// </list>
/// Every doorway gets a door. Vault doors start locked; every other door starts open. Each vault's key lies on a
/// random tile of a random room that is neither a vault nor the start room, never on the start, the stairs or
/// another key; since vaults are dead ends, the rest of the floor stays connected without passing any vault door.
/// </remarks>
internal static class SpecialRooms
{
    public const int MaxVaults = 2;
    public const int MaxTraps = 2;

    /// <summary>A laid-out floor waiting for its special rooms, and whether its schedule wants a safe area.</summary>
    public sealed record Layout(
        RoomGraph Graph, int FloorNumber, int StartRoom, int StairsRoom, Position Start, Position Stairs, bool WantsSafeArea);

    /// <summary>
    /// The roles, doors and keys for a floor, or null when it wants a safe area but no room qualifies, so the floor
    /// must be generated again.
    /// </summary>
    public static Plan? Assign(Layout layout, GameRandom random)
    {
        var (graph, floorNumber, startRoom, stairsRoom, start, stairs, wantsSafeArea) = layout;
        var count = graph.Rooms.Count;
        var neighbours = Neighbours(graph);
        var fromStart = Distances(neighbours, startRoom);
        var fromStairs = Distances(neighbours, stairsRoom);
        var roles = new RoomRole[count];

        bool Free(int room) => room != startRoom && room != stairsRoom && roles[room] == RoomRole.None;

        if (floorNumber == Floors.Count)
        {
            roles[stairsRoom] = RoomRole.BossArena;
        }

        if (Farthest(Enumerable.Range(0, count).Where(Free), fromStart) is { } lair)
        {
            roles[lair] = RoomRole.Lair;
        }

        if (wantsSafeArea)
        {
            if (Farthest(Enumerable.Range(0, count).Where(room => Free(room) && neighbours[room].Count == 1), fromStairs) is not { } safe)
            {
                return null;
            }

            roles[safe] = RoomRole.SafeArea;
        }

        // Each free room that fits, in id order, takes the role on an even chance, up to the limit.
        void Sprinkle(RoomRole role, Func<int, bool> fits, int limit)
        {
            var given = 0;
            for (var room = 0; room < count && given < limit; room++)
            {
                if (Free(room) && fits(room) && random.NextInt(0, 2) == 0)
                {
                    roles[room] = role;
                    given++;
                }
            }
        }

        Sprinkle(RoomRole.Vault, room => neighbours[room].Count == 1, MaxVaults);
        Sprinkle(RoomRole.Trap, room => IsChokepoint(neighbours, room), MaxTraps);

        var doors = new List<Door>();
        foreach (var edge in graph.Edges)
        {
            doors.Add(new Door(edge.DoorA, roles[edge.A] == RoomRole.Vault ? DoorState.Locked : DoorState.Open));
            doors.Add(new Door(edge.DoorB, roles[edge.B] == RoomRole.Vault ? DoorState.Locked : DoorState.Open));
        }

        var keys = new List<KeyPlacement>();
        var keyRooms = Enumerable.Range(0, count).Where(room => room != startRoom && roles[room] != RoomRole.Vault).ToList();
        foreach (var door in doors.Where(door => door.State == DoorState.Locked))
        {
            var room = graph.Rooms[keyRooms[random.NextInt(0, keyRooms.Count)]].Bounds;
            var tiles = (
                from y in Enumerable.Range(room.Y, room.Height)
                from x in Enumerable.Range(room.X, room.Width)
                let tile = new Position(x, y)
                where tile != start && tile != stairs && !keys.Exists(key => key.At == tile)
                select tile).ToList();
            keys.Add(new KeyPlacement(tiles[random.NextInt(0, tiles.Count)], door.At));
        }

        return new Plan(new ValueList<RoomRole>(roles), new ValueList<Door>(doors), new ValueList<KeyPlacement>(keys));
    }

    /// <summary>The rooms' roles by id, the doors in edge order, and the keys in the order of their doors.</summary>
    public sealed record Plan(ValueList<RoomRole> Roles, ValueList<Door> Doors, ValueList<KeyPlacement> Keys);

    /// <summary>The candidate farthest from the origin of <paramref name="distances"/>; the lowest id on a tie; null if none.</summary>
    private static int? Farthest(IEnumerable<int> candidates, int[] distances)
    {
        int? best = null;
        foreach (var room in candidates)
        {
            if (best is not { } current || distances[room] > distances[current])
            {
                best = room;
            }
        }

        return best;
    }

    /// <summary>Whether the other rooms fall apart without <paramref name="room"/>: an articulation point.</summary>
    private static bool IsChokepoint(List<int>[] neighbours, int room)
    {
        if (neighbours.Length < 3 || neighbours[room].Count < 2)
        {
            return false;
        }

        var seen = new bool[neighbours.Length];
        seen[room] = true;
        var first = neighbours[room][0];
        seen[first] = true;
        var reached = 1;
        var frontier = new Queue<int>([first]);
        while (frontier.TryDequeue(out var at))
        {
            foreach (var next in neighbours[at])
            {
                if (!seen[next])
                {
                    seen[next] = true;
                    reached++;
                    frontier.Enqueue(next);
                }
            }
        }

        return reached < neighbours.Length - 1;
    }

    private static List<int>[] Neighbours(RoomGraph graph)
    {
        var neighbours = new List<int>[graph.Rooms.Count];
        for (var i = 0; i < neighbours.Length; i++)
        {
            neighbours[i] = [];
        }

        foreach (var edge in graph.Edges)
        {
            neighbours[edge.A].Add(edge.B);
            neighbours[edge.B].Add(edge.A);
        }

        return neighbours;
    }

    private static int[] Distances(List<int>[] neighbours, int from)
    {
        var distances = new int[neighbours.Length];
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

        return distances;
    }
}
