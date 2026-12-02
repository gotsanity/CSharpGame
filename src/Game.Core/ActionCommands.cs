namespace Game.Core;

/// <summary>
/// A single-key player action whose rules have not been built yet. The simulation accepts and records it, so
/// input translation and replays already carry it, but applying it changes nothing until its slice lands.
/// </summary>
public abstract record PendingActionCommand(long Tick, CreatureId Creature) : CreatureCommand(Tick, Creature)
{
    internal override void ApplyTo(World world)
    {
    }
}

/// <summary>Pick up what lies on the creature's tile.</summary>
public sealed record PickUpCommand(long Tick, CreatureId Creature) : PendingActionCommand(Tick, Creature);

/// <summary>Open or close an adjacent door.</summary>
public sealed record OpenCloseCommand(long Tick, CreatureId Creature) : PendingActionCommand(Tick, Creature);

/// <summary>Try to hide (a Stealth check).</summary>
public sealed record HideCommand(long Tick, CreatureId Creature) : PendingActionCommand(Tick, Creature);

/// <summary>Search the surroundings (a Perception check).</summary>
public sealed record SearchCommand(long Tick, CreatureId Creature) : PendingActionCommand(Tick, Creature);

/// <summary>Start a rest.</summary>
public sealed record RestCommand(long Tick, CreatureId Creature) : PendingActionCommand(Tick, Creature);

/// <summary>Take the stairs down, when standing on them.</summary>
public sealed record TakeStairsCommand(long Tick, CreatureId Creature) : PendingActionCommand(Tick, Creature);

/// <summary>Select the next visible hostile as the target.</summary>
public sealed record CycleTargetCommand(long Tick, CreatureId Creature) : PendingActionCommand(Tick, Creature);
