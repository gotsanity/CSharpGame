namespace Game.Core;

/// <summary>
/// Something that happened in the world, on the tick it happened. Events, together with snapshots of state,
/// are how a front end learns what the simulation did (ADR-0003).
/// </summary>
public abstract record GameEvent(long Tick);

public sealed record WorldPaused(long Tick) : GameEvent(Tick);

public sealed record WorldResumed(long Tick) : GameEvent(Tick);

public sealed record CreatureMoved(long Tick, CreatureId Creature, Position From, Position To) : GameEvent(Tick);

/// <summary>A creature tried to step into a tile it cannot enter. Its held move ends.</summary>
public sealed record CreatureBlocked(long Tick, CreatureId Creature, Position At, Direction Direction) : GameEvent(Tick);

/// <summary>A creature's torch burned out after its hour of world time. Its light is gone.</summary>
public sealed record TorchBurnedOut(long Tick, CreatureId Creature) : GameEvent(Tick);

/// <summary>A creature took the stairs down and arrived at <paramref name="At"/>, the start of floor <paramref name="Floor"/>.</summary>
public sealed record CreatureDescended(long Tick, CreatureId Creature, int Floor, Position At) : GameEvent(Tick);

/// <summary>A creature tried to take the stairs where there are none, so nothing happened.</summary>
public sealed record NoStairsHere(long Tick, CreatureId Creature, Position At) : GameEvent(Tick);

/// <summary>Why a command addressed to a creature did nothing.</summary>
public enum IgnoredBecause
{
    /// <summary>The creature was here once but no longer is: left on another floor, or (later) dead.</summary>
    CreatureGone,

    /// <summary>No creature has been given that id yet.</summary>
    CreatureNotYetPresent,
}

/// <summary>A command addressed to <paramref name="Creature"/> did nothing, because that creature is not in the world.</summary>
public sealed record CommandIgnored(long Tick, CreatureId Creature, IgnoredBecause Reason) : GameEvent(Tick);
