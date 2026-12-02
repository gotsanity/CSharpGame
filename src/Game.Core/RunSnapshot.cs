namespace Game.Core;

/// <summary>A read-only view of a run's state at the end of the last processed tick.</summary>
/// <param name="Seed">The run seed.</param>
/// <param name="Tick">Ticks processed so far. Advances 1:1 with real time, paused or not; commands are stamped against it.</param>
/// <param name="WorldTick">Ticks of world time elapsed. Frozen while the world is paused.</param>
/// <param name="Paused">Whether the world is paused.</param>
/// <param name="Map">The current floor.</param>
/// <param name="Player">The player's creature.</param>
public sealed record RunSnapshot(ulong Seed, long Tick, long WorldTick, bool Paused, TileMap Map, CreatureSnapshot Player);

/// <param name="Position">The tile the creature stands on.</param>
/// <param name="SpeedFeet">Walking speed in feet per 6-second round.</param>
public sealed record CreatureSnapshot(Position Position, int SpeedFeet);
