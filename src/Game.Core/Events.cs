namespace Game.Core;

/// <summary>Something that happened in the world, on the tick it happened. Events are the only output channel to a front end.</summary>
public abstract record GameEvent(long Tick);

public sealed record PlayerMoved(long Tick, Position From, Position To) : GameEvent(Tick);
