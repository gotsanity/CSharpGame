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
    private const int FeetPerTile = 5;
    private const int PlayerSpeedFeet = 30;

    // Movement is paid for in foot-ticks so it stays in integers: a creature earns its speed (ft per round)
    // every tick, and a step costs one tile's feet times the ticks in a round. 30 ft => 300 / 30 = 10 ticks a step.
    private const int StepCost = FeetPerTile * TicksPerRound;

    private readonly ulong _seed;
    private readonly TileMap _map;
    private readonly SortedDictionary<long, List<Command>> _pending = [];
    private readonly List<GameEvent> _events = [];
    private readonly List<Command> _inputLog = [];
    private Position _playerPosition;
    private Direction? _playerHeading;
    // A creature at rest has a full step banked, so a fresh move steps at once; it never banks more than one.
    private int _playerMovementBudget = StepCost;
    private long _tick;
    private long _worldTick;
    private bool _paused;

    private Run(ulong seed)
    {
        _seed = seed;
        var random = new GameRandom(seed);
        _map = TileMap.Room(width: random.NextInt(15, 41), height: random.NextInt(8, 21));
        _playerPosition = new Position(random.NextInt(1, _map.Width - 1), random.NextInt(1, _map.Height - 1));
    }

    public static Run Create(ulong seed) => new(seed);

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
        new(_seed, _tick, _worldTick, _paused, _map, new CreatureSnapshot(_playerPosition, PlayerSpeedFeet));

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
        _playerMovementBudget = Math.Min(StepCost, _playerMovementBudget + PlayerSpeedFeet);
        if (_playerHeading is { } heading && _playerMovementBudget >= StepCost)
        {
            var from = _playerPosition;
            var to = from.Step(heading);
            if (_map[to] == Tile.Floor)
            {
                _playerPosition = to;
                _playerMovementBudget -= StepCost;
                _events.Add(new PlayerMoved(_tick, from, to));
            }
            else
            {
                // Bumping stops the creature rather than retrying every tick; the step stays banked.
                _playerHeading = null;
                _events.Add(new PlayerBlocked(_tick, from, heading));
            }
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
                    _playerHeading = move.Direction;
                    break;
                case StopCommand:
                    _playerHeading = null;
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
