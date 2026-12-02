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

    /// <summary>The other creatures the player can see right now, in id order.</summary>
    public IEnumerable<CreatureSnapshot> VisibleCreatures => Creatures.Where(c => c.Id != PlayerId && Sight.CanSee(c.Position));
}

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
}
