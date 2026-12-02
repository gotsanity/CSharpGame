namespace Game.Core;

/// <summary>Which algorithm lays out a floor. MST rooms (#7) and cellular-automata caves (#8) join BSP here.</summary>
public enum GeneratorType
{
    /// <summary>Binary space partitioning: rooms in the leaves of a recursive split, joined along the split tree.</summary>
    Bsp,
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
    Position Stairs);

/// <summary>The rooms of a floor and the corridors between them. Room ids are indexes into <see cref="Rooms"/>.</summary>
public sealed record RoomGraph(ValueList<Room> Rooms, ValueList<RoomEdge> Edges);

/// <param name="Id">The room's index in its graph.</param>
/// <param name="Bounds">The room's floor tiles, inside its walls.</param>
/// <param name="Area">
/// The region of the map the generator gave the room (for BSP, its leaf of the split). Two rooms are adjacent,
/// and may be joined by a corridor, when their areas touch.
/// </param>
public sealed record Room(int Id, TileRect Bounds, TileRect Area);

/// <summary>A corridor joining two rooms, stored with <see cref="A"/> less than <see cref="B"/>.</summary>
public readonly record struct RoomEdge(int A, int B);
