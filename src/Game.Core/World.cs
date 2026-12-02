using System.Collections.Immutable;

namespace Game.Core;

/// <summary>
/// The world state a run's commands act on and its ticks advance: the floor, its creatures, pause, and what the
/// player can see and has seen.
/// </summary>
internal sealed class World
{
    // Kept in id order, so every per-tick pass over creatures runs in a stable order (ADR-0003).
    private readonly List<Creature> _creatures = [];
    private readonly List<GameEvent> _events;
    private readonly bool[] _explored;
    private Creature? _viewer;

    public World(TileMap map, List<GameEvent> events)
    {
        Map = map;
        _events = events;
        _explored = new bool[map.Width * map.Height];
        Sight = new Sight(map.Width, map.Height, ImmutableArray.Create(new byte[map.Width * map.Height]));
    }

    public TileMap Map { get; }

    public bool Paused { get; private set; }

    public long WorldTick { get; private set; }

    /// <summary>What the viewer (the player) can see at the end of the last world tick.</summary>
    public Sight Sight { get; private set; }

    public Creature AddCreature(
        Position position, int speedFeet, int darkvisionFeet = 0, bool carriesLitTorch = false, MonsterDefinition? monster = null)
    {
        var creature = new Creature(new CreatureId(_creatures.Count + 1), position, speedFeet, darkvisionFeet, carriesLitTorch, monster);
        _creatures.Add(creature);
        UpdateVision();
        return creature;
    }

    /// <summary>Makes <paramref name="creature"/> the one whose sight and explored map the world tracks.</summary>
    public void SetViewer(Creature creature)
    {
        _viewer = creature;
        UpdateVision();
    }

    public bool HasCreature(CreatureId id) => FindCreature(id) is not null;

    public bool IsOccupied(Position position) => _creatures.Exists(c => c.Position == position);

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

        var sightChanged = false;
        foreach (var creature in _creatures)
        {
            sightChanged |= creature.AdvanceMovement(Map, tick, _events);
        }

        foreach (var creature in _creatures)
        {
            sightChanged |= creature.AdvanceTorch(tick, _events);
        }

        // Sight only changes when a creature (and any light it carries) moves or a light goes out.
        if (sightChanged)
        {
            UpdateVision();
        }

        WorldTick++;
    }

    public ValueList<CreatureSnapshot> SnapshotCreatures() => new(_creatures.Select(c => c.Snapshot()));

    public ExploredMap SnapshotExplored() => new(Map.Width, Map.Height, ImmutableArray.Create(_explored));

    private void UpdateVision()
    {
        if (_viewer is null)
        {
            return;
        }

        var lights = new List<LightSource>();
        foreach (var creature in _creatures)
        {
            if (creature.Light is { } light)
            {
                lights.Add(light);
            }
        }

        Sight = Vision.SightOf(Map, _viewer.Position, _viewer.DarkvisionFeet, lights);
        for (var y = 0; y < Map.Height; y++)
        {
            for (var x = 0; x < Map.Width; x++)
            {
                _explored[y * Map.Width + x] |= Sight.CanSee(new Position(x, y));
            }
        }
    }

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
