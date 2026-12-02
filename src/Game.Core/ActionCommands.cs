namespace Game.Core;

/// <summary>
/// A single-key player action whose rules have not been built yet. The simulation accepts and records it, so
/// input translation and replays already carry it, but applying it changes nothing until its slice lands.
/// </summary>
public abstract record PendingActionCommand(long Tick, CreatureId Creature) : CreatureCommand(Tick, Creature)
{
    internal override void ApplyTo(World world, Creature creature)
    {
    }
}

/// <summary>Pick up what lies on the creature's tile.</summary>
public sealed record PickUpCommand(long Tick, CreatureId Creature) : PendingActionCommand(Tick, Creature);

/// <summary>
/// Open or close the door next to the creature in <paramref name="Direction"/>. A locked door opens, and stays
/// unlocked, only for a creature holding its key; a door with something standing in it cannot be closed.
/// </summary>
/// <param name="Direction">Where the door is; null means the creature's only adjacent door, if it has just one.</param>
public sealed record OpenCloseCommand(long Tick, CreatureId Creature, Direction? Direction) : CreatureCommand(Tick, Creature)
{
    internal override void ApplyTo(World world, Creature creature) => world.OpenOrClose(creature, Direction, Tick);

    internal override void Validate(World world)
    {
        if (Direction is { } direction && !Enum.IsDefined(direction))
        {
            throw new ArgumentOutOfRangeException("command", direction, "Not a direction.");
        }

        base.Validate(world);
    }
}

/// <summary>The two kinds of rest in SRD 5.2.1.</summary>
public enum RestKind
{
    Short,
    Long,
}

/// <summary>Try to hide (a Stealth check).</summary>
public sealed record HideCommand(long Tick, CreatureId Creature) : PendingActionCommand(Tick, Creature);

/// <summary>Search the surroundings (a Perception check).</summary>
public sealed record SearchCommand(long Tick, CreatureId Creature) : PendingActionCommand(Tick, Creature);

/// <summary>Start a short or long rest.</summary>
public sealed record RestCommand(long Tick, CreatureId Creature, RestKind Kind) : PendingActionCommand(Tick, Creature)
{
    internal override void Validate(World world)
    {
        if (!Enum.IsDefined(Kind))
        {
            throw new ArgumentOutOfRangeException("command", Kind, "Not a kind of rest.");
        }

        base.Validate(world);
    }
}

/// <summary>
/// Select the next visible hostile as the target, in id order (a stable order), wrapping around. With no hostile
/// in sight it clears the target. Only the player has a sight to cycle through.
/// </summary>
public sealed record CycleTargetCommand(long Tick, CreatureId Creature) : CreatureCommand(Tick, Creature)
{
    internal override void ApplyTo(World world, Creature creature) => world.CycleTarget(creature);
}
