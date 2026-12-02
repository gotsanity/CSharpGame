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
}

/// <param name="Id">The creature's id.</param>
/// <param name="Position">The tile the creature stands on.</param>
/// <param name="SpeedFeet">Walking speed in feet per 6-second round.</param>
/// <param name="Heading">The direction of the held move, or null when standing still.</param>
/// <param name="MovementBudget">Progress toward the next step, in foot-ticks out of <see cref="StepCost"/>.</param>
public sealed record CreatureSnapshot(CreatureId Id, Position Position, int SpeedFeet, Direction? Heading, int MovementBudget)
{
    /// <summary>
    /// What one 5-ft step costs, in foot-ticks. A creature earns its speed (ft per round) every tick, and a step
    /// costs 5 ft times the 60 ticks in a round, so movement stays in integers: at 30 ft a step takes 10 ticks.
    /// Diagonal steps cost the same 5 ft.
    /// </summary>
    public const int StepCost = 5 * Run.TicksPerRound;
}
