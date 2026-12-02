namespace Game.Core;

/// <summary>
/// The simulation seam. A run is created from a seed, takes tick-stamped commands,
/// is advanced N ticks at a time by its caller, and reports back through events and snapshots.
/// </summary>
/// <remarks>
/// Ticks are 1/10 s. <see cref="Advance"/> processes ticks in order; processing tick T first applies
/// every command stamped T, then, unless the world is paused, moves the world on by one tick.
/// The clock itself (<see cref="RunSnapshot.Tick"/>) keeps counting while paused, so commands such as
/// unpause can still be stamped against real time.
/// </remarks>
public sealed class Run
{
    public const int TicksPerSecond = 10;
    public const int TicksPerRound = 6 * TicksPerSecond;
    private const int PlayerSpeedFeet = 30;

    private readonly ulong _seed;
    private readonly TileMap _map;
    // Kept in id order, so every per-tick pass over creatures runs in a stable order (ADR-0003).
    private readonly List<Creature> _creatures = [];
    private readonly SortedDictionary<long, List<Command>> _pending = [];
    private readonly List<GameEvent> _events = [];
    private readonly List<Command> _inputLog = [];
    private long _tick;
    private long _worldTick;
    private bool _paused;

    private Run(ulong seed)
    {
        _seed = seed;
        var random = new GameRandom(seed);
        _map = TileMap.Room(width: random.NextInt(15, 41), height: random.NextInt(8, 21));
        var start = new Position(random.NextInt(1, _map.Width - 1), random.NextInt(1, _map.Height - 1));
        PlayerId = AddCreature(start, PlayerSpeedFeet).Id;
    }

    public static Run Create(ulong seed) => new(seed);

    /// <summary>The player's creature.</summary>
    public CreatureId PlayerId { get; }

    /// <summary>Every event emitted so far, oldest first.</summary>
    public IReadOnlyList<GameEvent> Events => _events;

    /// <summary>
    /// Every command applied so far, in the order it applied. Submitting this log to a new run with the
    /// same seed replays this one exactly (ADR-0003).
    /// </summary>
    public IReadOnlyList<Command> InputLog => _inputLog;

    /// <summary>Queue a command. Its tick must not already have been processed.</summary>
    public void Submit(Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentOutOfRangeException.ThrowIfLessThan(command.Tick, _tick, nameof(command));

        if (!_pending.TryGetValue(command.Tick, out var commands))
        {
            _pending[command.Tick] = commands = [];
        }

        commands.Add(command);
    }

    public void Advance(int ticks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        for (var i = 0; i < ticks; i++)
        {
            Step();
        }
    }

    public RunSnapshot Snapshot() =>
        new(_seed, _tick, _worldTick, _paused, _map, PlayerId, new ValueList<CreatureSnapshot>(_creatures.Select(c => c.Snapshot())));

    private Creature AddCreature(Position position, int speedFeet)
    {
        var creature = new Creature(new CreatureId(_creatures.Count + 1), position, speedFeet);
        _creatures.Add(creature);
        return creature;
    }

    private Creature CreatureWith(CreatureId id) => _creatures.Single(c => c.Id == id);

    private void Step()
    {
        ApplyCommandsFor(_tick);
        if (!_paused)
        {
            AdvanceWorld();
        }

        _tick++;
    }

    /// <summary>Moves the world on by one tick. Nothing here runs while the world is paused.</summary>
    private void AdvanceWorld()
    {
        foreach (var creature in _creatures)
        {
            creature.AdvanceMovement(_map, _tick, _events);
        }

        _worldTick++;
    }

    private void ApplyCommandsFor(long tick)
    {
        if (!_pending.Remove(tick, out var commands))
        {
            return;
        }

        foreach (var command in commands)
        {
            _inputLog.Add(command);
            switch (command)
            {
                case MoveCommand move:
                    CreatureWith(move.Creature).Heading = move.Direction;
                    break;
                case StopCommand stop:
                    CreatureWith(stop.Creature).Heading = null;
                    break;
                case TogglePauseCommand:
                    _paused = !_paused;
                    _events.Add(_paused ? new WorldPaused(tick) : new WorldResumed(tick));
                    break;
                default:
                    throw new ArgumentException($"Unknown command {command.GetType().Name}.", nameof(command));
            }
        }
    }
}
