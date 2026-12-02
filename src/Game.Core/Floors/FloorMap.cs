namespace Game.Core;

/// <summary>Which algorithm lays out a floor: BSP or MST rooms, or caves.</summary>
public enum GeneratorType
{
    /// <summary>Binary space partitioning: rooms in the leaves of a recursive split, joined along the split tree.</summary>
    Bsp,

    /// <summary>Rooms scattered over the map, joined along the minimum spanning tree of their Delaunay triangulation.</summary>
    Mst,

    /// <summary>
    /// Cellular-automata caves: irregular chambers grown by smoothing random rock, joined by narrow passages. Its
    /// rooms are the chambers. Not room-based, so never used for floor 10.
    /// </summary>
    Cave,
}

/// <summary>A generated floor: the tile grid, the room graph, and where the player starts and the stairs down are.</summary>
/// <param name="Number">The floor number, 1 at the top.</param>
/// <param name="Generator">The algorithm that laid it out.</param>
/// <param name="Tiles">The tile grid.</param>
/// <param name="Rooms">The rooms and the corridors joining them.</param>
/// <param name="StartRoom">The id of the room the player starts in.</param>
/// <param name="StairsRoom">The id of the room holding the stairs down.</param>
/// <param name="Start">The tile the player starts on.</param>
/// <param name="Stairs">The tile of the stairs down.</param>
public sealed record FloorMap(
    int Number,
    GeneratorType Generator,
    TileMap Tiles,
    RoomGraph Rooms,
    int StartRoom,
    int StairsRoom,
    Position Start,
    Position Stairs)
{
    /// <summary>Each room's special role, by room id (<see cref="SpecialRooms"/>). Empty for a floor built without roles.</summary>
    public ValueList<RoomRole> Roles { get; init; } = new([]);

    /// <summary>The doors in the floor's doorways, as they stand when the floor is generated.</summary>
    public ValueList<Door> Doors { get; init; } = new([]);

    /// <summary>The keys lying on the floor, one for each locked door.</summary>
    public ValueList<KeyPlacement> Keys { get; init; } = new([]);
}

/// <summary>The rooms of a floor and the corridors between them. Room ids are indexes into <see cref="Rooms"/>.</summary>
public sealed record RoomGraph(ValueList<Room> Rooms, ValueList<RoomEdge> Edges);

/// <param name="Id">The room's index in its graph.</param>
/// <param name="Bounds">
/// The room's floor tiles, inside its walls; always clear floor. A cave chamber's floor is irregular, so its bounds
/// are the largest rectangle of clear floor inside it, and the rest of the chamber lies around them.
/// </param>
/// <param name="Area">
/// The region of the map the generator gave the room. For BSP it is the room's leaf of the split, and two rooms are
/// adjacent, and may be joined by a corridor, when their areas touch. For MST it is the room with its walls and a
/// ring of free tiles, no two areas overlap, and rooms are adjacent when their centres are Delaunay neighbours. For
/// caves it is the zone the chamber grew in, and chambers are adjacent when their zones touch.
/// </param>
public sealed record Room(int Id, TileRect Bounds, TileRect Area);

/// <summary>A corridor joining two rooms, stored with <see cref="A"/> less than <see cref="B"/>.</summary>
/// <param name="A">The lower room id.</param>
/// <param name="B">The higher room id.</param>
/// <param name="DoorA">The corridor's doorway: the one opening in room A's wall it passes through.</param>
/// <param name="DoorB">The corridor's doorway in room B's wall.</param>
public readonly record struct RoomEdge(int A, int B, Position DoorA, Position DoorB)
{
    public RoomPair Pair => new(A, B);
}

/// <summary>Two rooms, by id, with <see cref="A"/> less than <see cref="B"/>: a corridor that exists or could.</summary>
public readonly record struct RoomPair
{
    public RoomPair(int a, int b)
    {
        if (a == b)
        {
            throw new ArgumentException("A pair needs two different rooms.", nameof(b));
        }

        (A, B) = a < b ? (a, b) : (b, a);
    }

    public int A { get; }

    public int B { get; }

    public override string ToString() => $"{A}-{B}";
}
