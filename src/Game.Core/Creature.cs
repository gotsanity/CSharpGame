namespace Game.Core;

/// <summary>A creature in the world: where it stands, where it is heading, and how far it is toward its next step.</summary>
internal sealed class Creature
{
    public Creature(
        CreatureId id, Position position, int speedFeet, int darkvisionFeet = 0, bool carriesLitTorch = false, MonsterDefinition? monster = null)
    {
        Id = id;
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
    public Direction? Heading { get; set; }

    /// <summary>
    /// Progress toward the next step, in foot-ticks (see <see cref="CreatureSnapshot.StepCost"/>). A creature at
    /// rest has a whole step banked, so a fresh move steps on its first tick (ADR-0001); it never banks more.
    /// </summary>
    public int MovementBudget { get; private set; } = CreatureSnapshot.StepCost;

    /// <summary>
    /// One world tick of movement: earn speed toward the next step, then take it if it is paid for.
    /// Returns whether the creature moved.
    /// </summary>
    public bool AdvanceMovement(TileMap map, long tick, List<GameEvent> events)
    {
        MovementBudget = Math.Min(CreatureSnapshot.StepCost, MovementBudget + SpeedFeet);
        if (Heading is not { } heading || MovementBudget < CreatureSnapshot.StepCost)
        {
            return false;
        }

        var from = Position;
        var to = from.Step(heading);
        if (map[to] == Tile.Floor)
        {
            Position = to;
            MovementBudget -= CreatureSnapshot.StepCost;
            events.Add(new CreatureMoved(tick, Id, from, to));
            return true;
        }
        else
        {
            // Bumping stops the creature rather than retrying every tick; the step stays banked.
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

    public CreatureSnapshot Snapshot() => new(Id, Position, SpeedFeet, Heading, MovementBudget, DarkvisionFeet, TorchTicksLeft)
    {
        MonsterId = Monster?.Id,
        Name = Monster?.Name,
        Glyph = Monster?.Glyph,
    };
}
