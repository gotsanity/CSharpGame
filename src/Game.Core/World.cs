using System.Collections.Immutable;

namespace Game.Core;

/// <summary>
/// The world state a run's commands act on and its ticks advance: the floor, its doors and keys, its creatures,
/// pause, and what the player can see and has seen. Combat, targeting and monster behavior are in World.Combat.cs.
/// </summary>
internal sealed partial class World
{
    // Kept in id order, so every per-tick pass over creatures runs in a stable order (ADR-0003).
    private readonly List<Creature> _creatures = [];
    private readonly List<GameEvent> _events;
    private readonly GameRandom _random;
    // Exactly one of these is set: the world stands either on a hand-built floor or on a generated one.
    private readonly TileMap? _handBuiltMap;
    private GeneratedFloor? _generated;
    private readonly List<Door> _doors = [];
    private readonly List<KeyPlacement> _keys = [];
    private readonly List<Position> _keysHeld = [];
    private bool[] _explored;

    // The floor as creatures and sight meet it: its tiles, with every door that is not open standing as a wall.
    private TileMap _blocking;
    private Creature? _viewer;
    private int _lastId;

    /// <summary>A world on a hand-built floor. It has no stairs, so the run stays on it.</summary>
    public World(TileMap map, List<GameEvent> events, GameRandom random)
        : this(events, map, random)
    {
        _handBuiltMap = map;
    }

    /// <summary>A world on <paramref name="floor"/>, generated for the run with seed <paramref name="runSeed"/>.</summary>
    public World(FloorMap floor, ulong runSeed, List<GameEvent> events, GameRandom random)
        : this(events, floor.Tiles, random)
    {
        _generated = new GeneratedFloor(floor, runSeed);
        _doors.AddRange(floor.Doors);
        _keys.AddRange(floor.Keys);
        _blocking = BlockingMap();
    }

    private World(List<GameEvent> events, TileMap map, GameRandom random)
    {
        _events = events;
        _random = random;
        _blocking = map;
        _explored = new bool[map.Width * map.Height];
        Sight = Unseen(map);
    }

    public TileMap Map => _generated?.Floor.Tiles ?? _handBuiltMap ?? throw new InvalidOperationException("The world has no floor.");

    /// <summary>The number of the floor the world is on; a hand-built floor counts as floor 1.</summary>
    public int FloorNumber => _generated?.Floor.Number ?? 1;

    /// <summary>Where the stairs down are, or null on the last floor or a hand-built one, which have none.</summary>
    public Position? Stairs => _generated is { Floor: var floor } && floor.Number < Floors.Count ? floor.Stairs : null;

    public bool Paused { get; private set; }

    public long WorldTick { get; private set; }

    /// <summary>Whether the run is over (the player died): the world no longer advances.</summary>
    public bool Ended { get; private set; }

    /// <summary>What the viewer (the player) can see at the end of the last world tick.</summary>
    public Sight Sight { get; private set; }

    public Creature AddCreature(
        Position position,
        int speedFeet,
        CombatStats stats,
        int darkvisionFeet = 0,
        bool carriesLitTorch = false,
        MonsterDefinition? monster = null)
    {
        var creature = new Creature(new CreatureId(++_lastId), position, speedFeet, stats, darkvisionFeet, carriesLitTorch, monster);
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

    /// <summary>Whether <paramref name="id"/> is the player's creature.</summary>
    public bool IsPlayer(CreatureId id) => _viewer?.Id == id;

    /// <summary>Whether <paramref name="id"/> has ever been given to a creature, whether or not it is still here.</summary>
    public bool HasIssued(CreatureId id) => id.Value >= 1 && id.Value <= _lastId;

    /// <summary>
    /// The creature with this id, or null if it is not in the world to act: left on another floor, or dead. A dead
    /// creature stays in snapshots, so its id still names it, but commands for it are ignored.
    /// </summary>
    public Creature? TryCreature(CreatureId id) => FindCreature(id) is { IsDead: false } creature ? creature : null;

    /// <summary>Records that <paramref name="command"/> did nothing because its creature is not in the world.</summary>
    public void Ignore(CreatureCommand command) =>
        _events.Add(new CommandIgnored(
            command.Tick,
            command.Creature,
            HasIssued(command.Creature) ? IgnoredBecause.CreatureGone : IgnoredBecause.CreatureNotYetPresent));

    /// <summary>Whether a living creature stands on the tile.</summary>
    public bool IsOccupied(Position position) => _creatures.Exists(c => !c.IsDead && c.Position == position);

    /// <summary>
    /// Whether a monster may be put down on <paramref name="position"/>: not in a doorway, where it would hold a door
    /// open or stand in a locked one, and not inside a vault, which is sealed until the player unlocks it.
    /// </summary>
    public bool CanStartIn(Position position) =>
        !_doors.Exists(door => door.At == position)
        && (_generated is not { Floor: var floor }
            || !floor.Rooms.Rooms.Any(room =>
                room.Id < floor.Roles.Count && floor.Roles[room.Id] == RoomRole.Vault && room.Bounds.Contains(position)));

    /// <summary>The creature with this id, which the caller knows is here (the player always is).</summary>
    public Creature Creature(CreatureId id) =>
        FindCreature(id) ?? throw new InvalidOperationException($"No creature {id} in the world.");

    public void TogglePause(long tick)
    {
        // Attacks already taken this tick stay queued: they resolve, in initiative order with the monsters' own, on
        // the world tick they were taken, once the world moves on again.
        Paused = !Paused;
        _events.Add(Paused ? new WorldPaused(tick) : new WorldResumed(tick));
    }

    /// <summary>
    /// Takes <paramref name="creature"/> down to the start of the next floor if it stands on the stairs; otherwise
    /// says there are no stairs here. The world moves to the new floor with it, leaving the other creatures behind:
    /// a fresh explored map, and sight recomputed at once.
    /// </summary>
    public void TakeStairs(Creature creature, long tick)
    {
        var id = creature.Id;
        // Only the player changes floors for now: a monster on the stairs stays on its floor.
        if (creature.Position != Stairs || creature != _viewer || _generated is not { } current)
        {
            _events.Add(new NoStairsHere(tick, id, creature.Position));
            return;
        }

        var next = Floors.Generate(current.RunSeed, current.Floor.Number + 1);
        _generated = current with { Floor = next };

        // Doors and keys belong to their floor too, and so do the keys the player was holding.
        _doors.Clear();
        _doors.AddRange(next.Doors);
        _keys.Clear();
        _keys.AddRange(next.Keys);
        _keysHeld.Clear();
        _blocking = BlockingMap();

        // Monsters belong to their floor: those of the floor above stay there. Ids are never reused.
        _creatures.RemoveAll(other => other != creature);
        EndCombatIfOver(tick);
        _explored = new bool[Map.Width * Map.Height];
        Sight = Unseen(Map);
        creature.PlaceAt(next.Start);
        UpdateVision();
        _events.Add(new CreatureDescended(tick, id, next.Number, next.Start));
    }

    /// <summary>Moves the world on by one tick, unless it is paused or the run is over.</summary>
    public void Advance(long tick)
    {
        if (Paused || Ended)
        {
            return;
        }

        AdvanceMonsters(tick);
        ResolveQueuedAttacks(tick);
        if (Ended)
        {
            // The player died this tick: nothing else moves, burns or counts as elapsed.
            return;
        }

        var sightChanged = false;
        foreach (var creature in _creatures)
        {
            if (creature.AdvanceMovement(_blocking, IsOccupied, tick, _events))
            {
                sightChanged = true;
                PickUpKey(creature, tick);
            }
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

        // Creatures without light step into and out of sight without the sight itself changing.
        RefreshTarget();
        WorldTick++;
    }

    /// <summary>
    /// Opens or closes the door next to <paramref name="creature"/> in <paramref name="direction"/>, or its only
    /// adjacent door when no direction is given. A locked door opens only for a holder of its key, and stays unlocked.
    /// </summary>
    public void OpenOrClose(Creature creature, Direction? direction, long tick)
    {
        int index;
        if (direction is { } toward)
        {
            index = _doors.FindIndex(door => door.At == creature.Position.Step(toward));
        }
        else
        {
            var adjacent = Enum.GetValues<Direction>()
                .Select(around => _doors.FindIndex(door => door.At == creature.Position.Step(around)))
                .Where(found => found >= 0)
                .ToList();
            if (adjacent.Count > 1)
            {
                // Between doors, the one it faces; if it faces none of them, it must say which.
                var faced = creature.Facing is { } facing ? _doors.FindIndex(door => door.At == creature.Position.Step(facing)) : -1;
                if (faced < 0)
                {
                    _events.Add(new SeveralDoorsHere(tick, creature.Id));
                    return;
                }

                adjacent = [faced];
            }

            index = adjacent.Count == 1 ? adjacent[0] : -1;
        }

        if (index < 0)
        {
            _events.Add(new NoDoorToOpenOrClose(tick, creature.Id, direction));
            return;
        }

        var at = _doors[index].At;
        switch (_doors[index].State)
        {
            case DoorState.Open when IsOccupied(at):
                _events.Add(new DoorwayBlocked(tick, creature.Id, at));
                return;
            case DoorState.Open:
                _doors[index] = new Door(at, DoorState.Closed);
                _events.Add(new DoorClosed(tick, creature.Id, at));
                break;
            case DoorState.Locked when creature != _viewer || !_keysHeld.Contains(at):
                _events.Add(new DoorIsLocked(tick, creature.Id, at));
                return;
            case DoorState.Locked:
                _doors[index] = new Door(at, DoorState.Open);
                _events.Add(new DoorUnlocked(tick, creature.Id, at));
                break;
            default:
                _doors[index] = new Door(at, DoorState.Open);
                _events.Add(new DoorOpened(tick, creature.Id, at));
                break;
        }

        _blocking = BlockingMap();
        UpdateVision();
    }

    public ValueList<Door> SnapshotDoors() => new(_doors);

    public ValueList<KeyPlacement> SnapshotKeys() => new(_keys);

    public ValueList<Position> SnapshotKeysHeld() => new(_keysHeld);

    public ValueList<SpecialRoom> SnapshotSpecialRooms() =>
        _generated is { Floor: var floor }
            ? new(floor.Rooms.Rooms
                .Where(room => room.Id < floor.Roles.Count && floor.Roles[room.Id] != RoomRole.None)
                .Select(room => new SpecialRoom(room.Id, floor.Roles[room.Id], room.Bounds)))
            : new([]);

    public ValueList<CreatureSnapshot> SnapshotCreatures() => new(_creatures.Select(c => c.Snapshot(WorldTick)));

    public ExploredMap SnapshotExplored() => new(Map.Width, Map.Height, ImmutableArray.Create(_explored));

    /// <summary>The generated floor underfoot, and the run seed the floors below are generated from.</summary>
    private sealed record GeneratedFloor(FloorMap Floor, ulong RunSeed);

    /// <summary>
    /// Keys are picked up by walking onto them. Only the player picks them up for now; items proper come with #33.
    /// </summary>
    private void PickUpKey(Creature creature, long tick)
    {
        if (creature != _viewer || _keys.FindIndex(key => key.At == creature.Position) is not (>= 0 and var index))
        {
            return;
        }

        var key = _keys[index];
        _keys.RemoveAt(index);
        _keysHeld.Add(key.Door);
        _events.Add(new KeyPickedUp(tick, creature.Id, key.At, key.Door));
    }

    private TileMap BlockingMap()
    {
        var map = Map;
        if (_doors.TrueForAll(door => door.State == DoorState.Open))
        {
            return map;
        }

        var tiles = new Tile[map.Width * map.Height];
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                tiles[y * map.Width + x] = map[new Position(x, y)];
            }
        }

        foreach (var door in _doors)
        {
            if (door.State != DoorState.Open && map.Contains(door.At))
            {
                tiles[door.At.Y * map.Width + door.At.X] = Tile.Wall;
            }
        }

        return TileMap.FromTiles(map.Width, map.Height, tiles);
    }

    private static Sight Unseen(TileMap map) =>
        new(map.Width, map.Height, ImmutableArray.Create(new byte[map.Width * map.Height]));

    private void UpdateVision()
    {
        if (_viewer is null)
        {
            return;
        }

        Sight = Vision.SightOf(_blocking, _viewer.Position, _viewer.DarkvisionFeet, Lights());
        for (var y = 0; y < Map.Height; y++)
        {
            for (var x = 0; x < Map.Width; x++)
            {
                _explored[y * Map.Width + x] |= Sight.CanSee(new Position(x, y));
            }
        }

        RefreshTarget();
    }

    private List<LightSource> Lights()
    {
        var lights = new List<LightSource>();
        foreach (var creature in _creatures)
        {
            if (creature.Light is { } light)
            {
                lights.Add(light);
            }
        }

        return lights;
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
