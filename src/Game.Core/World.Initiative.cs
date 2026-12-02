namespace Game.Core;

/// <summary>
/// Combat as a state the world is in: when it starts and ends, initiative and surprise, the order that actions
/// landing on the same tick resolve in, and the bonus action.
/// </summary>
/// <remarks>
/// <para>
/// Combat starts the first time, with no fight on, that a hostile notices the player or the player attacks a
/// hostile. Every living hostile that perceives the player at that moment joins, and so does the player; a hostile
/// that notices the player later joins the fight in progress. Combat ends when no living hostile on the floor is
/// hunting the player: when the last of them dies, or when the player takes the stairs and leaves them behind.
/// </para>
/// <para>
/// Surprise means being caught unaware. The player is surprised when the hostiles that start a fight by noticing it
/// are all out of its sight; a hostile is surprised when the player attacks it while it cannot perceive the player.
/// The one who starts a fight with an attack is never surprised, and that opening attack lands at once.
/// </para>
/// </remarks>
internal sealed partial class World
{
    /// <summary>How many ticks of the first action cooldown each point of initiative has already done.</summary>
    private const int TicksPerInitiativePoint = Run.TicksPerRound / 20;

    // Attacks taken this tick, waiting to resolve in initiative order once every creature has chosen what to do.
    private readonly List<(Creature Attacker, CreatureId Target)> _queuedAttacks = [];

    /// <summary>Whether a fight is on.</summary>
    public bool InCombat { get; private set; }

    /// <summary>
    /// Uses <paramref name="creature"/>'s bonus action for <paramref name="name"/> if it is ready, putting it on its
    /// own cooldown and leaving the action alone; otherwise rejects the attempt with an event. Returns whether it was
    /// used, so the caller then applies what the bonus action does.
    /// </summary>
    public bool TryUseBonusAction(Creature creature, string name, long tick)
    {
        if (Paused)
        {
            _events.Add(new ActionRejected(tick, creature.Id, ActionRejection.Paused));
            return false;
        }

        if (creature.BonusActionCooldownTicks(WorldTick) is var left and > 0)
        {
            _events.Add(new ActionRejected(tick, creature.Id, ActionRejection.BonusActionOnCooldown, left));
            return false;
        }

        creature.UseBonusAction(WorldTick);
        _events.Add(new BonusActionUsed(tick, creature.Id, name));
        return true;
    }

    /// <summary>
    /// Initiative order: the higher total first, then the higher Dexterity modifier, then the lower id. A creature
    /// out of combat (it has no initiative) comes after every one in it.
    /// </summary>
    private static int InitiativeOrder(Creature a, Creature b)
    {
        var byTotal = (b.Initiative ?? int.MinValue).CompareTo(a.Initiative ?? int.MinValue);
        if (byTotal != 0)
        {
            return byTotal;
        }

        var byDexterity = b.Stats.InitiativeBonus.CompareTo(a.Stats.InitiativeBonus);
        return byDexterity != 0 ? byDexterity : a.Id.Value.CompareTo(b.Id.Value);
    }

    /// <summary>A hostile perceives the player when it can see it, or stands right next to it and hears it.</summary>
    private bool Perceives(Creature monster, Creature player) =>
        CanSee(monster, player) || Vision.Distance(monster.Position, player.Position) <= 1;

    /// <summary>The living hostiles, in id order, that have not noticed the player yet but perceive it now.</summary>
    private List<Creature> Noticing(Creature player) =>
        _creatures.Where(m => m.IsHostile && !m.IsDead && !m.Aware && Perceives(m, player)).ToList();

    /// <summary>
    /// Brings hostiles into the fight against the player, starting combat if none is on: each notices the player,
    /// and everyone joining rolls initiative.
    /// </summary>
    /// <param name="noticing">Hostiles that perceive the player, in id order; none of them is surprised.</param>
    /// <param name="ambushed">A hostile the player attacks while it cannot perceive the player: it is surprised.</param>
    /// <param name="playerAttacks">Whether the player brings this about by attacking, so it cannot be surprised.</param>
    private void Engage(Creature player, List<Creature> noticing, Creature? ambushed, bool playerAttacks, long tick)
    {
        var joining = noticing.Select(m => (Creature: m, Surprised: false)).ToList();
        if (ambushed is not null)
        {
            joining.Add((ambushed, true));
            joining.Sort((a, b) => a.Creature.Id.Value.CompareTo(b.Creature.Id.Value));
        }

        foreach (var (monster, _) in joining)
        {
            monster.Aware = true;
            _events.Add(new CreatureNoticed(tick, monster.Id, player.Id));
        }

        if (!InCombat)
        {
            InCombat = true;
            _events.Add(new CombatStarted(tick));
            var ambushedByUnseen = !playerAttacks && !noticing.Exists(m => Sight.CanSee(m.Position));
            joining.Insert(0, (player, ambushedByUnseen));
        }

        // Rolled in id order, so the draws from the run's generator never depend on who wins; told in initiative order.
        var rolls = joining.ConvertAll(j => RollInitiative(j.Creature, j.Surprised, tick));
        var told = joining.Zip(rolls).OrderBy(j => j.First.Creature, Comparer<Creature>.Create(InitiativeOrder));
        foreach (var (_, rolled) in told)
        {
            _events.Add(rolled);
        }
    }

    /// <summary>
    /// d20 + Dexterity modifier, with Disadvantage when surprised (SRD 5.2.1). Each point of the total is
    /// <see cref="TicksPerInitiativePoint"/> ticks of the first action cooldown already done, so 20 or more acts at
    /// once and 0 or less waits a whole round; a surprised creature waits the whole round whatever it rolls.
    /// </summary>
    private InitiativeRolled RollInitiative(Creature creature, bool surprised, long tick)
    {
        var mode = surprised ? RollMode.Disadvantage : RollMode.Normal;
        var d20s = surprised ? new[] { Roll(20), Roll(20) } : [Roll(20)];
        var d20 = surprised ? Math.Min(d20s[0], d20s[1]) : d20s[0];
        var modifier = creature.Stats.InitiativeBonus;
        var done = surprised ? 0 : Math.Clamp(d20 + modifier, 0, 20) * TicksPerInitiativePoint;
        creature.JoinCombat(d20 + modifier, Run.TicksPerRound - done, WorldTick);
        return new InitiativeRolled(tick, creature.Id, mode, new ValueList<int>(d20s), d20, modifier, surprised, creature.ActionCooldownTicks(WorldTick));
    }

    /// <summary>Resolves the attacks taken this tick in initiative order, each checked again against what came before it.</summary>
    private void ResolveQueuedAttacks(long tick)
    {
        if (_queuedAttacks.Count == 0)
        {
            return;
        }

        var queued = _queuedAttacks.OrderBy(q => q.Attacker, Comparer<Creature>.Create(InitiativeOrder)).ToList();
        _queuedAttacks.Clear();
        foreach (var (attacker, targetId) in queued)
        {
            if (Ended)
            {
                return;
            }

            // A creature queued twice (a command and its own behavior) acts once: the first spends its action.
            if (attacker.IsDead || attacker.Stats.Attack is not { } attack || attacker.ActionCooldownTicks(WorldTick) > 0)
            {
                continue;
            }

            // An attack earlier in the tick may have killed the target, or the stairs taken it out of the world.
            if (FindCreature(targetId) is not { IsDead: false } target)
            {
                _events.Add(new ActionRejected(tick, attacker.Id, ActionRejection.NoTarget));
                continue;
            }

            if (Vision.Distance(attacker.Position, target.Position) > attack.ReachTiles)
            {
                _events.Add(new ActionRejected(tick, attacker.Id, ActionRejection.OutOfReach));
                continue;
            }

            ResolveAttack(attacker, target, attack, tick);
        }
    }

    /// <summary>Ends combat once no living hostile in the world is hunting the player.</summary>
    private void EndCombatIfOver(long tick)
    {
        if (!InCombat || _creatures.Exists(c => c.IsHostile && !c.IsDead && c.Aware))
        {
            return;
        }

        InCombat = false;
        foreach (var creature in _creatures)
        {
            creature.LeaveCombat();
        }

        _events.Add(new CombatEnded(tick));
    }
}
