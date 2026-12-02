namespace Game.Core;

/// <summary>
/// Combat started: a hostile noticed the player, or the player attacked a hostile, while no fight was on. The
/// <see cref="InitiativeRolled"/> events of everyone who joined follow it.
/// </summary>
public sealed record CombatStarted(long Tick) : GameEvent(Tick);

/// <summary>
/// A creature joined combat and rolled initiative: d20 + its Dexterity modifier. The total decides how much of its
/// first action cooldown is already done (3 ticks per point, so 20 or more is ready at once), and the order its
/// actions resolve in when several land on the same tick. Rolled at the start of combat for everyone in it, or on
/// joining for a hostile that notices the player later.
/// </summary>
/// <param name="Mode">Disadvantage when surprised (SRD 5.2.1), otherwise normal.</param>
/// <param name="D20s">Every d20 rolled, in the order rolled: one, or two when surprised.</param>
/// <param name="D20">The d20 kept.</param>
/// <param name="Modifier">The Dexterity modifier added.</param>
/// <param name="Surprised">Whether it was caught unaware, so its first action cooldown starts full.</param>
/// <param name="CooldownTicks">World ticks until its first action is ready, out of <see cref="Run.TicksPerRound"/>.</param>
public sealed record InitiativeRolled(
    long Tick,
    CreatureId Creature,
    RollMode Mode,
    ValueList<int> D20s,
    int D20,
    int Modifier,
    bool Surprised,
    int CooldownTicks) : GameEvent(Tick)
{
    public int Total => D20 + Modifier;
}

/// <summary>Combat is over: no living hostile on the floor is hunting the player any more. Initiative is forgotten.</summary>
public sealed record CombatEnded(long Tick) : GameEvent(Tick);

/// <summary>A creature used its bonus action, which is now on its own 6-second cooldown.</summary>
/// <param name="Name">What it did, e.g. "Cunning Action (Dash)".</param>
public sealed record BonusActionUsed(long Tick, CreatureId Creature, string Name) : GameEvent(Tick);
