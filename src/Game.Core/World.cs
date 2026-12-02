namespace Game.Core;

/// <summary>The world state a run's commands act on and its ticks advance: the floor, its creatures, and pause.</summary>
internal sealed class World
{
    // Kept in id order, so every per-tick pass over creatures runs in a stable order (ADR-0003).
    private readonly List<Creature> _creatures = [];
    private readonly List<GameEvent> _events;

    public World(TileMap map, List<GameEvent> events)
    {
        Map = map;
        _events = events;
    }

    public TileMap Map { get; }

    public bool Paused { get; private set; }

    public long WorldTick { get; private set; }

    public Creature AddCreature(Position position, int speedFeet)
    {
        var creature = new Creature(new CreatureId(_creatures.Count + 1), position, speedFeet);
        _creatures.Add(creature);
        return creature;
    }

    public bool HasCreature(CreatureId id) => FindCreature(id) is not null;

    /// <summary>The creature with this id. Commands are validated on submit, so the id is known to exist.</summary>
    public Creature Creature(CreatureId id) =>
        FindCreature(id) ?? throw new InvalidOperationException($"No creature {id}; commands must be validated on submit.");

    public void TogglePause(long tick)
    {
        Paused = !Paused;
        _events.Add(Paused ? new WorldPaused(tick) : new WorldResumed(tick));
    }

    /// <summary>Moves the world on by one tick, unless it is paused.</summary>
    public void Advance(long tick)
    {
        if (Paused)
        {
            return;
        }

        foreach (var creature in _creatures)
        {
            creature.AdvanceMovement(Map, tick, _events);
        }

        WorldTick++;
    }

    public ValueList<CreatureSnapshot> SnapshotCreatures() => new(_creatures.Select(c => c.Snapshot()));

    private Creature? FindCreature(CreatureId id)
    {
        foreach (var creature in _creatures)
        {
            if (creature.Id == id)
            {
                return creature;
            }
        }

        return null;
    }
}
