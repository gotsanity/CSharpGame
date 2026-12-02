namespace Game.Core;

/// <summary>
/// The simulation seam. A run is created from a seed, the loaded content and a created character, takes tick-stamped commands,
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

    /// <summary>
    /// How far, in tiles (king's-move distance), a content monster starts from the player when the floor has room;
    /// on a floor too small for that, it starts on any free floor tile.
    /// </summary>
    public const int MonsterStartDistanceTiles = 4;

    private readonly ulong _seed;
    private readonly RunSetup? _setup;
    private readonly Character? _character;
    private readonly ContentFingerprint? _content;
    private readonly World _world;
    private readonly SortedDictionary<long, List<Command>> _pending = [];
    private readonly List<GameEvent> _events = [];
    private readonly List<Command> _inputLog = [];
    private readonly IReadOnlyList<GameEvent> _eventsView;
    private long _tick;

    private Run(ulong seed, RunSetup? setup, ContentCatalog content, Character? character)
    {
        _seed = seed;
        _setup = setup;
        _character = character;
        _content = FingerprintOf(content);
        _eventsView = _events.AsReadOnly();
        var random = new GameRandom(seed);
        var loadout = (character is null ? PlayerLoadout.Default(content) : PlayerLoadout.Of(character, content)).Stats();
        if (setup is null)
        {
            var floor = Floors.Generate(seed, 1);
            _world = new World(floor, seed, _events, random);
            var start = floor.Start;

            // The player sets out with a lit torch, and its character's Speed and darkvision (from its species) if it has one.
            var player = _world.AddCreature(
                start, character?.SpeedFeet ?? PlayerSpeedFeet, loadout, character?.DarkvisionFeet ?? 0, carriesLitTorch: true);
            _world.SetViewer(player);
            PlayerId = player.Id;
        }
        else
        {
            _world = new World(setup.Map, _events, random);
            for (var i = 0; i < setup.Creatures.Count; i++)
            {
                // A character's Speed and darkvision replace the setup's for the player.
                var creature = setup.Creatures[i];
                var played = i == RunSetup.PlayerIndex ? character : null;
                var stats = creature.Monster is { } monster ? CombatStats.Of(monster) : loadout;
                _world.AddCreature(
                    creature.Position,
                    played?.SpeedFeet ?? creature.SpeedFeet,
                    stats,
                    played?.DarkvisionFeet ?? creature.DarkvisionFeet,
                    creature.CarriesLitTorch,
                    creature.Monster);
            }

            var player = _world.Creature(new CreatureId(RunSetup.PlayerIndex + 1));
            _world.SetViewer(player);
            PlayerId = player.Id;
        }

        PlaceMonster(random, content);
    }

    /// <summary>A run from its seed alone: the floor its seed generates, no content, the player alone.</summary>
    public static Run Create(ulong seed) => Create(seed, setup: null, content: null);

    /// <summary>
    /// Creates a run on a hand-built floor instead of the one its seed would generate, with no content. The seed
    /// still drives every random roll. Throws if the setup has no creatures, or puts one off the floor or on another.
    /// </summary>
    public static Run Create(ulong seed, RunSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        return Create(seed, setup, content: null);
    }

    /// <summary>
    /// Creates a run from a seed, an optional hand-built floor (null for the floor the seed generates) and the
    /// loaded content (null for none). The same arguments always give the same run. With content, the seed picks
    /// one monster from it and puts it on a free floor tile, at least <see cref="MonsterStartDistanceTiles"/> from
    /// the player where the floor allows.
    /// </summary>
    public static Run Create(ulong seed, RunSetup? setup, ContentCatalog? content) => Create(seed, setup, content, character: null);

    /// <summary>
    /// Creates a run as <see cref="Create(ulong, RunSetup?, ContentCatalog?)"/> does, with the player playing a created
    /// character (null for the plain player): the player takes the character's Speed and darkvision, the snapshot
    /// shows the character, and the record keeps it for replay. Throws if the character was not created from this
    /// content by <see cref="CharacterCreation.Create"/> (a character always needs content).
    /// </summary>
    public static Run Create(ulong seed, RunSetup? setup, ContentCatalog? content, Character? character)
    {
        if (setup is not null)
        {
            Validate(setup);
        }

        content ??= ContentCatalog.Empty;
        if (character is not null && content.IsEmpty)
        {
            throw new ArgumentException("A character needs the content it was created from, but the run was given none.", nameof(content));
        }

        if (character is not null && CharacterCreation.Create(content, character.Choices).Character != character)
        {
            throw new ArgumentException(
                "The character does not match what the character-creation rules make of its choices with this content: it was "
                + "created from other content or by other rules, or changed since. Create it with CharacterCreation.Create from "
                + "the run's content.",
                nameof(character));
        }

        return new(seed, setup, content, character);
    }

    /// <summary>
    /// Rebuilds a run that was created without content from its record alone. Throws if the record was made with
    /// content: replay that with <see cref="Replay(RunRecord, ContentCatalog?)"/> and the same content.
    /// </summary>
    public static Run Replay(RunRecord record) => Replay(record, content: null);

    /// <summary>
    /// Rebuilds a run from its record and the content it was created from (null for none): same seed, same setup,
    /// same commands, advanced to the same tick. Throws if the content's fingerprint is not the one the record pins,
    /// since different content would silently give a different run (ADR-0003).
    /// </summary>
    public static Run Replay(RunRecord record, ContentCatalog? content)
    {
        ArgumentNullException.ThrowIfNull(record);
        var given = FingerprintOf(content ?? ContentCatalog.Empty);
        if (given != record.ContentFingerprint)
        {
            throw new ArgumentException(
                $"The record was made with {Describe(record.ContentFingerprint)} but the replay was given {Describe(given)}. "
                + "Replay with the same content the run was created from.",
                nameof(content));
        }

        if (record.Commands.Any(c => c.Tick >= record.FinalTick))
        {
            throw new ArgumentException("Every recorded command must apply before the record's final tick.", nameof(record));
        }

        // Each command is submitted when the replay reaches its tick, as it was in the live run, so it is checked
        // against the creatures issued by then; a creature that appears partway through a run is no exception.
        var run = Create(record.Seed, record.Setup, content, record.Character);
        foreach (var command in record.Commands)
        {
            run.AdvanceTo(command.Tick);
            run.Submit(command);
        }

        run.AdvanceTo(record.FinalTick);
        return run;
    }

    /// <summary>Advances until <paramref name="tick"/> is the next tick to process; a tick can be any size a run reached.</summary>
    private void AdvanceTo(long tick)
    {
        while (_tick < tick)
        {
            Advance((int)Math.Min(int.MaxValue, tick - _tick));
        }
    }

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
    /// The seed, every command applied so far in the order it applied, and the current tick: enough for
    /// <see cref="Replay(RunRecord, ContentCatalog?)"/>, given the same content, to reproduce this run exactly (ADR-0003).
    /// The record pins that content by fingerprint. Commands queued for later ticks are not included.
    /// </summary>
    public RunRecord Record() => new(_seed, new ValueList<Command>(_inputLog), _tick, _setup, _content, _character);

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
        new(_seed, _tick, _world.WorldTick, _world.Paused, _world.Map, PlayerId, _world.SnapshotCreatures())
        {
            Sight = _world.Sight,
            Explored = _world.SnapshotExplored(),
            FloorNumber = _world.FloorNumber,
            Stairs = _world.Stairs,
            Ended = _world.Ended,
            Doors = _world.SnapshotDoors(),
            Keys = _world.SnapshotKeys(),
            KeysHeld = _world.SnapshotKeysHeld(),
            SpecialRooms = _world.SnapshotSpecialRooms(),
            Character = _character,
        };

    /// <summary>A run without content (or with empty content) records no fingerprint.</summary>
    private static ContentFingerprint? FingerprintOf(ContentCatalog content) => content.IsEmpty ? null : content.Fingerprint;

    private static string Describe(ContentFingerprint? fingerprint) =>
        fingerprint is { } f ? $"content with fingerprint {f}" : "no content";

    private static void Validate(RunSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup.Map, nameof(setup));
        ArgumentNullException.ThrowIfNull(setup.Creatures, nameof(setup));
        if (setup.Creatures.Count == 0)
        {
            throw new ArgumentException("A setup needs at least the player.", nameof(setup));
        }

        var taken = new HashSet<Position>();
        foreach (var creature in setup.Creatures)
        {
            if (!setup.Map[creature.Position].IsWalkable() || !taken.Add(creature.Position))
            {
                throw new ArgumentException($"A creature at {creature.Position} must stand on a free floor tile.", nameof(setup));
            }

            if (creature.SpeedFeet <= 0 || creature.DarkvisionFeet < 0)
            {
                throw new ArgumentException($"The creature at {creature.Position} needs a positive speed and no negative darkvision.", nameof(setup));
            }
        }
    }

    /// <summary>
    /// Puts one monster, chosen from the content by the seed, on a free floor tile; it hunts the player once it sees them.
    /// Its draws come after everything else at creation, so content never changes the floor or the start.
    /// </summary>
    private void PlaceMonster(GameRandom random, ContentCatalog content)
    {
        if (content.Monsters.Count == 0)
        {
            return;
        }

        var monster = content.Monsters[random.NextInt(0, content.Monsters.Count)];

        // Free floor tiles in row-major order (a stable order, ADR-0003); far ones if there are any.
        var map = _world.Map;
        var start = _world.Creature(PlayerId).Position;
        var free = new List<Position>();
        var far = new List<Position>();
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                var tile = new Position(x, y);
                if (!map[tile].IsWalkable() || _world.IsOccupied(tile) || !_world.CanStartIn(tile))
                {
                    continue;
                }

                free.Add(tile);
                if (Math.Max(Math.Abs(tile.X - start.X), Math.Abs(tile.Y - start.Y)) >= MonsterStartDistanceTiles)
                {
                    far.Add(tile);
                }
            }
        }

        var candidates = far.Count > 0 ? far : free;
        if (candidates.Count == 0)
        {
            return;
        }

        var position = candidates[random.NextInt(0, candidates.Count)];
        _world.AddCreature(position, monster.Speed.Walk, CombatStats.Of(monster), monster.DarkvisionFeet, carriesLitTorch: false, monster);
    }

    private void Step()
    {
        // Once the player has died the run is over: later commands are dropped, neither applied nor recorded, so a
        // front end can keep sending (key releases, say) while the death screen is up.
        if (_pending.Remove(_tick, out var commands) && !_world.Ended)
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
