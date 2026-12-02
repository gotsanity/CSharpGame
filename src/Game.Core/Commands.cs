namespace Game.Core;

/// <summary>
/// An input to the simulation, stamped with the tick it applies on. Commands for the same tick
/// apply in the order they were submitted. The seed plus the commands replay a run exactly.
/// </summary>
public abstract record Command(long Tick);

/// <summary>Start moving in a direction and keep moving, at the creature's speed, until stopped.</summary>
public sealed record MoveCommand(long Tick, CreatureId Creature, Direction Direction) : Command(Tick);

/// <summary>Stop a held move.</summary>
public sealed record StopCommand(long Tick, CreatureId Creature) : Command(Tick);

/// <summary>Freeze the world if it is running, or resume it if it is paused.</summary>
public sealed record TogglePauseCommand(long Tick) : Command(Tick);
