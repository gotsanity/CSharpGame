namespace Game.Core;

/// <summary>Something that happened in the world, on the tick it happened. Events are the only output channel to a front end.</summary>
public abstract record GameEvent(long Tick);

public sealed record WorldPaused(long Tick) : GameEvent(Tick);

public sealed record WorldResumed(long Tick) : GameEvent(Tick);

public sealed record PlayerMoved(long Tick, Position From, Position To) : GameEvent(Tick);

/// <summary>The player tried to step into a tile it cannot enter. The held move ends.</summary>
public sealed record PlayerBlocked(long Tick, Position At, Direction Direction) : GameEvent(Tick);
