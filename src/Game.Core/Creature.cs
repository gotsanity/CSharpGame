namespace Game.Core;

/// <summary>A creature in the world: where it stands, where it is heading, and how far it is toward its next step.</summary>
internal sealed class Creature
{
    public Creature(CreatureId id, Position position, int speedFeet)
    {
        Id = id;
        Position = position;
        SpeedFeet = speedFeet;
    }

    public CreatureId Id { get; }

    public Position Position { get; private set; }

    /// <summary>Walking speed in feet per 6-second round.</summary>
    public int SpeedFeet { get; }

    /// <summary>The direction of the held move, or null when standing still.</summary>
    public Direction? Heading { get; set; }

    /// <summary>
    /// Progress toward the next step, in foot-ticks (see <see cref="CreatureSnapshot.StepCost"/>). A creature at
    /// rest has a whole step banked, so a fresh move steps on its first tick (ADR-0001); it never banks more.
    /// </summary>
    public int MovementBudget { get; private set; } = CreatureSnapshot.StepCost;

    /// <summary>One world tick of movement: earn speed toward the next step, then take it if it is paid for.</summary>
    public void AdvanceMovement(TileMap map, long tick, List<GameEvent> events)
    {
        MovementBudget = Math.Min(CreatureSnapshot.StepCost, MovementBudget + SpeedFeet);
        if (Heading is not { } heading || MovementBudget < CreatureSnapshot.StepCost)
        {
            return;
        }

        var from = Position;
        var to = from.Step(heading);
        if (map[to] == Tile.Floor)
        {
            Position = to;
            MovementBudget -= CreatureSnapshot.StepCost;
            events.Add(new CreatureMoved(tick, Id, from, to));
        }
        else
        {
            // Bumping stops the creature rather than retrying every tick; the step stays banked.
            Heading = null;
            events.Add(new CreatureBlocked(tick, Id, from, heading));
        }
    }

    public CreatureSnapshot Snapshot() => new(Id, Position, SpeedFeet, Heading, MovementBudget);
}
