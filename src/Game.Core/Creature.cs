namespace Game.Core;

/// <summary>A creature in the world: where it stands, where it is heading, and how far it is toward its next step.</summary>
internal sealed class Creature
{
    public Creature(
        CreatureId id,
        Position position,
        int speedFeet,
        CombatStats stats,
        int darkvisionFeet = 0,
        bool carriesLitTorch = false,
        MonsterDefinition? monster = null)
    {
        Id = id;
        Stats = stats;
        HitPoints = stats.HitPoints;
        Monster = monster;
        Position = position;
        SpeedFeet = speedFeet;
        DarkvisionFeet = darkvisionFeet;
        TorchTicksLeft = carriesLitTorch ? Torch.BurnTicks : 0;
    }

    public CreatureId Id { get; }

    /// <summary>The content this creature was made from; null for the player and other setup creatures.</summary>
    public MonsterDefinition? Monster { get; }

    public Position Position { get; private set; }

    /// <summary>Armor class, hit point maximum and melee attack.</summary>
    public CombatStats Stats { get; }

    public int HitPoints { get; private set; }

    public bool IsDead { get; private set; }

    /// <summary>Monsters are hostile to the player; the player and other setup creatures are not.</summary>
    public bool IsHostile => Monster is not null;

    /// <summary>The world tick from which its action is ready again (ADR-0001: a 6-second cooldown).</summary>
    public long ActionReadyAt { get; private set; }

    /// <summary>The creature it has selected to attack, if any.</summary>
    public CreatureId? Target { get; set; }

    /// <summary>For a monster, whether it has noticed the player and is hunting it.</summary>
    public bool Aware { get; set; }

    /// <summary>World ticks until its action is ready; 0 when it is ready now.</summary>
    public int ActionCooldownTicks(long worldTick) => (int)Math.Max(0, ActionReadyAt - worldTick);

    /// <summary>Puts its action on cooldown: it is ready again a round (60 ticks) after <paramref name="worldTick"/>.</summary>
    public void UseAction(long worldTick) => ActionReadyAt = worldTick + Run.TicksPerRound;

    /// <summary>The world tick from which its bonus action is ready again: its own 6-second cooldown (ADR-0001).</summary>
    public long BonusActionReadyAt { get; private set; }

    /// <summary>World ticks until its bonus action is ready; 0 when it is ready now.</summary>
    public int BonusActionCooldownTicks(long worldTick) => (int)Math.Max(0, BonusActionReadyAt - worldTick);

    /// <summary>Puts its bonus action on cooldown, leaving its action alone.</summary>
    public void UseBonusAction(long worldTick) => BonusActionReadyAt = worldTick + Run.TicksPerRound;

    /// <summary>Its initiative total while it is in combat; null out of combat.</summary>
    public int? Initiative { get; private set; }

    /// <summary>
    /// Joins combat with initiative <paramref name="total"/>: its first action is ready <paramref name="cooldownTicks"/>
    /// after <paramref name="worldTick"/>, unless an action it already took keeps it busy for longer.
    /// </summary>
    public void JoinCombat(int total, int cooldownTicks, long worldTick)
    {
        Initiative = total;
        ActionReadyAt = Math.Max(ActionReadyAt, worldTick + cooldownTicks);
    }

    /// <summary>Leaves combat, forgetting its initiative. Its cooldowns run on as they were.</summary>
    public void LeaveCombat() => Initiative = null;

    /// <summary>Takes damage, never dropping below 0 hit points. Returns whether this killed it.</summary>
    public bool TakeDamage(int damage)
    {
        HitPoints = Math.Max(0, HitPoints - damage);
        if (HitPoints > 0 || IsDead)
        {
            return false;
        }

        IsDead = true;
        Heading = null;
        Target = null;
        return true;
    }

    /// <summary>Walking speed in feet per 6-second round.</summary>
    public int SpeedFeet { get; }

    /// <summary>How far darkvision reaches, in feet; 0 for none.</summary>
    public int DarkvisionFeet { get; }

    /// <summary>World ticks of light left in the torch it carries; 0 when it carries no lit torch.</summary>
    public int TorchTicksLeft { get; private set; }

    /// <summary>The light it carries, if any.</summary>
    public LightSource? Light =>
        TorchTicksLeft > 0 ? new LightSource(Position, Torch.BrightFeet / Vision.FeetPerTile, Torch.DimFeet / Vision.FeetPerTile) : null;

    /// <summary>The direction of the held move, or null when standing still.</summary>
    public Direction? Heading
    {
        get => _heading;
        set
        {
            _heading = value;
            Facing = value ?? Facing;
        }
    }

    /// <summary>The direction it last set out to move in, even if it has stopped since; null until it first moves.</summary>
    public Direction? Facing { get; private set; }

    private Direction? _heading;

    /// <summary>
    /// Progress toward the next step, in foot-ticks (see <see cref="CreatureSnapshot.StepCost"/>). A creature at
    /// rest has a whole step banked, so a fresh move steps on its first tick (ADR-0001); it never banks more.
    /// </summary>
    public int MovementBudget { get; private set; } = CreatureSnapshot.StepCost;

    /// <summary>
    /// One world tick of movement: earn speed toward the next step, then take it if it is paid for.
    /// Returns whether the creature moved.
    /// </summary>
    public bool AdvanceMovement(TileMap map, Func<Position, bool> isOccupied, long tick, List<GameEvent> events)
    {
        if (IsDead)
        {
            return false;
        }

        MovementBudget = Math.Min(CreatureSnapshot.StepCost, MovementBudget + SpeedFeet);
        if (Heading is not { } heading || MovementBudget < CreatureSnapshot.StepCost)
        {
            return false;
        }

        var from = Position;
        var to = from.Step(heading);
        if (map[to] == Tile.Floor && !isOccupied(to))
        {
            Position = to;
            MovementBudget -= CreatureSnapshot.StepCost;
            events.Add(new CreatureMoved(tick, Id, from, to));
            return true;
        }
        else
        {
            // Bumping into a wall or another creature stops the creature rather than retrying every tick; the step stays banked.
            Heading = null;
            events.Add(new CreatureBlocked(tick, Id, from, heading));
            return false;
        }
    }

    /// <summary>One world tick of a carried torch burning down. Returns whether it went out this tick.</summary>
    public bool AdvanceTorch(long tick, List<GameEvent> events)
    {
        if (TorchTicksLeft == 0)
        {
            return false;
        }

        TorchTicksLeft--;
        if (TorchTicksLeft > 0)
        {
            return false;
        }

        events.Add(new TorchBurnedOut(tick, Id));
        return true;
    }

    /// <summary>Puts the creature down on <paramref name="position"/>, standing still, as when it arrives on a new floor.</summary>
    public void PlaceAt(Position position)
    {
        Position = position;
        Heading = null;
    }

    public CreatureSnapshot Snapshot(long worldTick) => new(Id, Position, SpeedFeet, Heading, MovementBudget, DarkvisionFeet, TorchTicksLeft)
    {
        HitPoints = HitPoints,
        MaxHitPoints = Stats.HitPoints,
        ArmorClass = Stats.ArmorClass,
        IsDead = IsDead,
        IsHostile = IsHostile,
        ActionCooldownTicks = ActionCooldownTicks(worldTick),
        BonusActionCooldownTicks = BonusActionCooldownTicks(worldTick),
        Initiative = Initiative,
        Target = Target,
        MonsterId = Monster?.Id,
        Name = Monster?.Name,
        Glyph = Monster?.Glyph,
    };
}
