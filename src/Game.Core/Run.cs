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
    private readonly World _world;
    private readonly SortedDictionary<long, List<Command>> _pending = [];
    private readonly List<GameEvent> _events = [];
    private readonly List<Command> _inputLog = [];
    private readonly IReadOnlyList<GameEvent> _eventsView;
    private readonly IReadOnlyList<Command> _inputLogView;
    private long _tick;

    private Run(ulong seed)
    {
        _seed = seed;
        _eventsView = _events.AsReadOnly();
        _inputLogView = _inputLog.AsReadOnly();
        var random = new GameRandom(seed);
        var map = TileMap.Room(width: random.NextInt(15, 41), height: random.NextInt(8, 21));
        var start = new Position(random.NextInt(1, map.Width - 1), random.NextInt(1, map.Height - 1));
        _world = new World(map, _events);
        PlayerId = _world.AddCreature(start, PlayerSpeedFeet).Id;
    }

    public static Run Create(ulong seed) => new(seed);

    /// <summary>The player's creature.</summary>
    public CreatureId PlayerId { get; }

    /// <summary>Every event emitted so far, oldest first. A read-only view that grows as the run advances.</summary>
    public IReadOnlyList<GameEvent> Events => _eventsView;

    /// <summary>
    /// The events emitted after the first <paramref name="cursor"/> events, oldest first. A front end passes the
    /// number of events it has already read, then adds the length of the result to its cursor.
    /// </summary>
    public IReadOnlyList<GameEvent> EventsSince(int cursor)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cursor);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cursor, _events.Count);
        return _events.GetRange(cursor, _events.Count - cursor).AsReadOnly();
    }

    /// <summary>
    /// Every command applied so far, in the order it applied. Submitting this log to a new run with the
    /// same seed replays this one exactly (ADR-0003).
    /// </summary>
    public IReadOnlyList<Command> InputLog => _inputLogView;

    /// <summary>
    /// Queue a command. Throws, and queues nothing, if its tick has already been processed or it cannot
    /// apply (for example, it names a creature that does not exist).
    /// </summary>
    public void Submit(Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentOutOfRangeException.ThrowIfLessThan(command.Tick, _tick, nameof(command));
        command.Validate(_world);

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
        new(_seed, _tick, _world.WorldTick, _world.Paused, _world.Map, PlayerId, _world.SnapshotCreatures());

    private void Step()
    {
        if (_pending.Remove(_tick, out var commands))
        {
            foreach (var command in commands)
            {
                _inputLog.Add(command);
                command.ApplyTo(_world);
            }
        }

        _world.Advance(_tick);
        _tick++;
    }
}
