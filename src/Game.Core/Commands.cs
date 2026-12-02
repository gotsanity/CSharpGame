namespace Game.Core;

/// <summary>
/// An input to the simulation, stamped with the tick it applies on. Commands for the same tick
/// apply in the order they were submitted. The seed plus the commands replay a run exactly.
/// </summary>
/// <remarks>
/// The set of commands is closed: each one validates and applies itself through internal members, so no other
/// assembly can add a command the simulation does not know how to apply. <see cref="Validate"/> runs when the
/// command is submitted, so a bad command is rejected before anything in its tick is applied.
/// </remarks>
public abstract record Command(long Tick)
{
    /// <summary>Throws if this command cannot apply to the world. Called on submit.</summary>
    internal abstract void Validate(World world);

    /// <summary>Applies this already-validated command. Must not throw.</summary>
    internal abstract void ApplyTo(World world);
}

/// <summary>A command addressed to one creature.</summary>
/// <remarks>
/// Creatures come and go (the floor above's monsters stay behind on the stairs), so a command is accepted for any
/// creature id the run has issued, whether or not that creature is still there. When it applies to a creature that
/// is not there, or has died since, it does nothing but emit <see cref="CommandIgnored"/>.
/// </remarks>
public abstract record CreatureCommand(long Tick, CreatureId Creature) : Command(Tick)
{
    internal override void Validate(World world)
    {
        if (!world.HasIssued(Creature))
        {
            throw new ArgumentException($"There is no creature {Creature}.", "command");
        }
    }

    internal sealed override void ApplyTo(World world)
    {
        if (world.TryCreature(Creature) is { } creature)
        {
            ApplyTo(world, creature);
        }
        else
        {
            world.Ignore(this);
        }
    }

    /// <summary>Applies this command to its creature, which is known to be in the world. Must not throw.</summary>
    internal abstract void ApplyTo(World world, Creature creature);
}

/// <summary>Start moving in a direction and keep moving, at the creature's speed, until stopped.</summary>
public sealed record MoveCommand(long Tick, CreatureId Creature, Direction Direction) : CreatureCommand(Tick, Creature)
{
    internal override void Validate(World world)
    {
        if (!Enum.IsDefined(Direction))
        {
            throw new ArgumentOutOfRangeException("command", Direction, "Not a direction.");
        }

        base.Validate(world);
    }

    internal override void ApplyTo(World world, Creature creature) => creature.Heading = Direction;
}

/// <summary>Stop a held move.</summary>
public sealed record StopCommand(long Tick, CreatureId Creature) : CreatureCommand(Tick, Creature)
{
    internal override void ApplyTo(World world, Creature creature) => creature.Heading = null;
}

/// <summary>
/// Take the stairs down. Standing on them, the creature arrives at the start of the next floor; anywhere else,
/// or on the last floor, nothing happens but a <see cref="NoStairsHere"/> event.
/// </summary>
public sealed record TakeStairsCommand(long Tick, CreatureId Creature) : CreatureCommand(Tick, Creature)
{
    internal override void ApplyTo(World world, Creature creature) => world.TakeStairs(creature, Tick);
}

/// <summary>Freeze the world if it is running, or resume it if it is paused.</summary>
public sealed record TogglePauseCommand(long Tick) : Command(Tick)
{
    internal override void Validate(World world)
    {
    }

    internal override void ApplyTo(World world) => world.TogglePause(Tick);
}

/// <summary>
/// Pause the world if it is running; do nothing if it is already paused. A front end sends this when it falls
/// too far behind real time (ADR-0001), where a toggle could unpause a world the player had paused.
/// </summary>
public sealed record PauseCommand(long Tick) : Command(Tick)
{
    internal override void Validate(World world)
    {
    }

    internal override void ApplyTo(World world)
    {
        if (!world.Paused)
        {
            world.TogglePause(Tick);
        }
    }
}

/// <summary>
/// Attack the creature's current target with its melee attack, using its action. Rejected with an
/// <see cref="ActionRejected"/> event, changing nothing, if the action is still on cooldown, there is no target,
/// the target is out of reach, or the world is paused.
/// </summary>
public sealed record AttackCommand(long Tick, CreatureId Creature) : CreatureCommand(Tick, Creature)
{
    internal override void ApplyTo(World world, Creature creature) => world.Attack(creature, Tick);
}
