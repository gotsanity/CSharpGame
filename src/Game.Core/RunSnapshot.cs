namespace Game.Core;

/// <summary>A read-only view of a run's whole state at the end of the last processed tick.</summary>
/// <param name="Seed">The run seed.</param>
/// <param name="Tick">Ticks processed so far. Advances 1:1 with real time, paused or not; commands are stamped against it.</param>
/// <param name="WorldTick">Ticks of world time elapsed. Frozen while the world is paused.</param>
/// <param name="Paused">Whether the world is paused.</param>
/// <param name="Map">The current floor.</param>
/// <param name="PlayerId">Which creature is the player.</param>
/// <param name="Creatures">Every creature, in id order.</param>
public sealed record RunSnapshot(
    ulong Seed,
    long Tick,
    long WorldTick,
    bool Paused,
    TileMap Map,
    CreatureId PlayerId,
    ValueList<CreatureSnapshot> Creatures)
{
    public CreatureSnapshot Player => Creatures.Single(c => c.Id == PlayerId);

    /// <summary>What the player can see right now, and in what light.</summary>
    public required Sight Sight { get; init; }

    /// <summary>Every tile of the current floor the player has seen, including tiles now out of sight.</summary>
    public required ExploredMap Explored { get; init; }

    /// <summary>The number of the floor the player is on, from 1 to <see cref="Floors.Count"/>.</summary>
    public required int FloorNumber { get; init; }

    /// <summary>Where the stairs down are, or null where there are none: on the last floor, or a hand-built one.</summary>
    public required Position? Stairs { get; init; }

    /// <summary>The doors of the current floor as they stand now, in the floor's order. None on a hand-built floor.</summary>
    public required ValueList<Door> Doors { get; init; }

    /// <summary>The keys still lying on the current floor.</summary>
    public required ValueList<KeyPlacement> Keys { get; init; }

    /// <summary>The keys the player holds, each by the position of the door it unlocks. Left behind on the stairs.</summary>
    public required ValueList<Position> KeysHeld { get; init; }

    /// <summary>The current floor's rooms that have a special role, in room id order.</summary>
    public required ValueList<SpecialRoom> SpecialRooms { get; init; }

    /// <summary>Whether the run is over: the player has died, and the world has stopped.</summary>
    public bool Ended { get; init; }

    /// <summary>
    /// The created character the player plays: class, species, background, ability scores, hit point maximum, Armor
    /// Class, feats and starting equipment. Null for a run created without one.
    /// </summary>
    public Character? Character { get; init; }

    /// <summary>The other living creatures the player can see right now, in id order.</summary>
    public IEnumerable<CreatureSnapshot> VisibleCreatures => Creatures.Where(c => c.Id != PlayerId && !c.IsDead && Sight.CanSee(c.Position));

    /// <summary>The creature the player has selected to attack, if any: the nearest visible hostile unless Tab picked another.</summary>
    public CreatureSnapshot? Target => Player.Target is { } target ? Creatures.Single(c => c.Id == target) : null;
}

/// <summary>A room with a special role, and the floor tiles inside its walls.</summary>
public sealed record SpecialRoom(int Room, RoomRole Role, TileRect Bounds);

/// <param name="Id">The creature's id.</param>
/// <param name="Position">The tile the creature stands on.</param>
/// <param name="SpeedFeet">Walking speed in feet per 6-second round.</param>
/// <param name="Heading">The direction of the held move, or null when standing still.</param>
/// <param name="MovementBudget">Progress toward the next step, in foot-ticks out of <see cref="StepCost"/>.</param>
/// <param name="DarkvisionFeet">How far its darkvision reaches, in feet; 0 for none.</param>
/// <param name="TorchTicksLeft">World ticks of light left in its torch; 0 when it carries no lit torch.</param>
public sealed record CreatureSnapshot(
    CreatureId Id,
    Position Position,
    int SpeedFeet,
    Direction? Heading,
    int MovementBudget,
    int DarkvisionFeet = 0,
    int TorchTicksLeft = 0)
{
    /// <summary>
    /// What one 5-ft step costs, in foot-ticks. A creature earns its speed (ft per round) every tick, and a step
    /// costs 5 ft times the 60 ticks in a round, so movement stays in integers: at 30 ft a step takes 10 ticks.
    /// Diagonal steps cost the same 5 ft.
    /// </summary>
    public const int StepCost = 5 * Run.TicksPerRound;

    /// <summary>The content id of the monster this creature was made from; null for the player and other setup creatures.</summary>
    public string? MonsterId { get; init; }

    /// <summary>The monster's display name, from its content; null when <see cref="MonsterId"/> is.</summary>
    public string? Name { get; init; }

    /// <summary>The monster's map glyph, from its content; null when <see cref="MonsterId"/> is.</summary>
    public char? Glyph { get; init; }

    public int HitPoints { get; init; }

    public int MaxHitPoints { get; init; }

    public int ArmorClass { get; init; }

    /// <summary>Dead creatures stay in the snapshot (so ids stay valid), but no longer act, block or show on the map.</summary>
    public bool IsDead { get; init; }

    /// <summary>Whether it is hostile to the player: every monster is.</summary>
    public bool IsHostile { get; init; }

    /// <summary>World ticks until its action is ready again, out of <see cref="Run.TicksPerRound"/>; 0 when ready.</summary>
    public int ActionCooldownTicks { get; init; }

    /// <summary>World ticks until its bonus action is ready again, out of <see cref="Run.TicksPerRound"/>; 0 when ready.</summary>
    public int BonusActionCooldownTicks { get; init; }

    /// <summary>Its initiative total while it is in combat; null out of combat.</summary>
    public int? Initiative { get; init; }

    /// <summary>The creature it has selected to attack, if any.</summary>
    public CreatureId? Target { get; init; }
}
