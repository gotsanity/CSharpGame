namespace Game.Core;

/// <summary>How the d20 of an attack roll was rolled.</summary>
public enum RollMode
{
    /// <summary>One d20; also when Advantage and Disadvantage cancel out.</summary>
    Normal,

    /// <summary>Two d20s, keeping the higher.</summary>
    Advantage,

    /// <summary>Two d20s, keeping the lower.</summary>
    Disadvantage,
}

public enum AttackOutcome
{
    Miss,
    Hit,

    /// <summary>A natural 20: it hits whatever the AC, and its damage dice are rolled twice.</summary>
    CriticalHit,
}

/// <summary>The d20 side of an attack roll.</summary>
/// <param name="D20s">Every d20 rolled, in the order rolled: one, or two with Advantage or Disadvantage.</param>
/// <param name="D20">The d20 kept.</param>
/// <param name="Modifier">Everything added to the d20 (ability modifier and proficiency, or a stat block's bonus).</param>
public sealed record AttackRoll(RollMode Mode, ValueList<int> D20s, int D20, int Modifier)
{
    public int Total => D20 + Modifier;
}

/// <summary>The damage of a hit.</summary>
/// <param name="Dice">The dice expressions rolled, the first carrying the flat modifier; on a Critical Hit the dice counts are doubled.</param>
/// <param name="Rolls">Every die rolled, in the order rolled.</param>
/// <param name="Total">The damage dealt: the rolls plus the modifier, never below 0.</param>
public sealed record DamageRoll(ValueList<Dice> Dice, ValueList<int> Rolls, int Total, DamageType Type);

/// <summary>
/// One attack, fully resolved: who attacked whom with what, the d20 against the armor class, and the damage of a hit.
/// </summary>
/// <param name="Attack">The attack's name, e.g. "Longsword" or "Scimitar".</param>
/// <param name="ArmorClass">The target's AC the roll was made against.</param>
/// <param name="Damage">The damage dealt; null on a miss.</param>
/// <param name="TargetHitPoints">The target's hit points after the attack.</param>
public sealed record AttackResolved(
    long Tick,
    CreatureId Attacker,
    CreatureId Target,
    string Attack,
    AttackRoll Roll,
    int ArmorClass,
    AttackOutcome Outcome,
    DamageRoll? Damage,
    int TargetHitPoints) : GameEvent(Tick)
{
    public bool Hit => Outcome != AttackOutcome.Miss;
}

/// <summary>A monster noticed a creature and now hunts it.</summary>
public sealed record CreatureNoticed(long Tick, CreatureId Creature, CreatureId Noticed) : GameEvent(Tick);

/// <summary>A creature dropped to 0 hit points and died.</summary>
/// <param name="Killer">Who dealt the last damage.</param>
public sealed record CreatureDied(long Tick, CreatureId Creature, CreatureId Killer) : GameEvent(Tick);

/// <summary>The player died, so the run is over: the world stops and takes no more commands.</summary>
public sealed record RunEnded(long Tick, CreatureId Player, CreatureId Killer) : GameEvent(Tick);

public enum ActionRejection
{
    /// <summary>The action was used less than a round ago; see <see cref="ActionRejected.CooldownTicksLeft"/>.</summary>
    OnCooldown,

    /// <summary>There is no target to attack.</summary>
    NoTarget,

    /// <summary>The attacker has no attack to make (a creature whose stat block lists none).</summary>
    NoAttack,

    /// <summary>The target is beyond the attack's reach.</summary>
    OutOfReach,

    /// <summary>The world is paused: nothing acts until it resumes.</summary>
    Paused,

    /// <summary>The bonus action was used less than a round ago; see <see cref="ActionRejected.CooldownTicksLeft"/>.</summary>
    BonusActionOnCooldown,
}

/// <summary>An action was refused; nothing happened and its cooldown is unchanged.</summary>
/// <param name="CooldownTicksLeft">For <see cref="ActionRejection.OnCooldown"/>, the world ticks until it is ready; otherwise 0.</param>
public sealed record ActionRejected(long Tick, CreatureId Creature, ActionRejection Reason, int CooldownTicksLeft = 0) : GameEvent(Tick);
