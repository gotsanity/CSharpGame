namespace Game.Core;

/// <summary>Combat: targeting, attack resolution, death, and the minimal monster behavior of the melee slice.</summary>
internal sealed partial class World
{
    /// <summary>
    /// The attacker attacks its target with its melee attack, if its action is ready and the target is in reach;
    /// otherwise the attempt is rejected with an event and changes nothing. In combat the attack resolves later in
    /// the tick, in initiative order with every other action landing on it; an attack that starts combat lands at once.
    /// </summary>
    public void Attack(Creature attacker, long tick)
    {
        if (Paused)
        {
            _events.Add(new ActionRejected(tick, attacker.Id, ActionRejection.Paused));
            return;
        }

        if (attacker.ActionCooldownTicks(WorldTick) is var left and > 0)
        {
            _events.Add(new ActionRejected(tick, attacker.Id, ActionRejection.OnCooldown, left));
            return;
        }

        if (_queuedAttacks.Exists(q => q.Attacker == attacker))
        {
            // It has already acted this tick: once that resolves, its action is a whole round away.
            _events.Add(new ActionRejected(tick, attacker.Id, ActionRejection.OnCooldown, Run.TicksPerRound));
            return;
        }

        if (attacker.Stats.Attack is not { } attack)
        {
            _events.Add(new ActionRejected(tick, attacker.Id, ActionRejection.NoAttack));
            return;
        }

        if (attacker.Target is not { } targetId || FindCreature(targetId) is not { IsDead: false } target)
        {
            _events.Add(new ActionRejected(tick, attacker.Id, ActionRejection.NoTarget));
            return;
        }

        if (Vision.Distance(attacker.Position, target.Position) > attack.ReachTiles)
        {
            _events.Add(new ActionRejected(tick, attacker.Id, ActionRejection.OutOfReach));
            return;
        }

        if (attacker == _viewer && target is { IsHostile: true, Aware: false })
        {
            var opening = !InCombat;
            if (opening)
            {
                // The opening attack spends the action before initiative is rolled, so the roll reports the real wait.
                attacker.UseAction(WorldTick);
            }

            var noticing = Noticing(attacker);
            Engage(attacker, noticing, noticing.Contains(target) ? null : target, playerAttacks: true, tick);
            if (opening)
            {
                ResolveAttack(attacker, target, attack, tick);
                return;
            }
        }

        if (!InCombat)
        {
            ResolveAttack(attacker, target, attack, tick);
            return;
        }

        _queuedAttacks.Add((attacker, target.Id));
    }

    /// <summary>
    /// Selects the next visible hostile after the current target, in id order, wrapping around: a stable order
    /// however the creatures move. Only the player (the viewer) has a sight to pick from.
    /// </summary>
    public void CycleTarget(Creature creature)
    {
        if (creature != _viewer)
        {
            return;
        }

        var visible = _creatures.Where(IsTargetableByViewer).ToList();
        if (visible.Count == 0)
        {
            creature.Target = null;
            return;
        }

        var current = creature.Target?.Value ?? 0;
        creature.Target = (visible.FirstOrDefault(c => c.Id.Value > current) ?? visible[0]).Id;
    }

    /// <summary>
    /// Keeps the player's target valid: a target that died or left sight is dropped, and with none selected the
    /// nearest visible hostile (lowest id on a tie) becomes the target, and stays it until it dies or leaves sight.
    /// </summary>
    private void RefreshTarget()
    {
        if (_viewer is not { IsDead: false } viewer)
        {
            return;
        }

        // A target left behind on the floor above is no longer in the world at all.
        if (viewer.Target is { } id && (FindCreature(id) is not { } current || !IsTargetableByViewer(current)))
        {
            viewer.Target = null;
        }

        if (viewer.Target is null)
        {
            Creature? nearest = null;
            foreach (var creature in _creatures)
            {
                if (IsTargetableByViewer(creature)
                    && (nearest is null || Vision.Distance(viewer.Position, creature.Position) < Vision.Distance(viewer.Position, nearest.Position)))
                {
                    nearest = creature;
                }
            }

            viewer.Target = nearest?.Id;
        }
    }

    private bool IsTargetableByViewer(Creature creature) => creature.IsHostile && !creature.IsDead && Sight.CanSee(creature.Position);

    /// <summary>
    /// Minimal monster behavior until monster AI (#28): a monster that can see the player, or is right next to it,
    /// notices it, joining combat (or starting it), and hunts it from then on. It closes in a step at a time and,
    /// once the player is within reach, attacks whenever its action is ready; the attacks resolve afterwards, in
    /// initiative order (<see cref="ResolveQueuedAttacks"/>).
    /// </summary>
    private void AdvanceMonsters(long tick)
    {
        if (_viewer is not { } player)
        {
            return;
        }

        // The player is never hidden yet (Hide comes later), so a monster right next to it hears it even unseen.
        if (Noticing(player) is { Count: > 0 } noticing)
        {
            Engage(player, noticing, ambushed: null, playerAttacks: false, tick);
        }

        foreach (var monster in _creatures)
        {
            if (!monster.IsHostile || monster.IsDead || !monster.Aware)
            {
                continue;
            }

            monster.Target = player.Id;
            var reach = monster.Stats.Attack?.ReachTiles ?? 1;
            if (Vision.Distance(monster.Position, player.Position) <= reach)
            {
                monster.Heading = null;
                if (monster.Stats.Attack is not null && monster.ActionCooldownTicks(WorldTick) == 0
                    && !_queuedAttacks.Exists(q => q.Attacker == monster))
                {
                    _queuedAttacks.Add((monster, player.Id));
                }
            }
            else
            {
                monster.Heading = StepToward(monster.Position, player.Position);
            }
        }
    }

    /// <summary>
    /// The direction of the free floor tile that brings <paramref name="from"/> closest to <paramref name="to"/>:
    /// fewest steps, then straightest line, then the first direction in enum order. Null if no step gets closer.
    /// Pathfinding around obstacles comes with monster AI (#28).
    /// </summary>
    private Direction? StepToward(Position from, Position to)
    {
        var best = (Steps: Vision.Distance(from, to), Line: SquaredDistance(from, to));
        Direction? choice = null;
        foreach (var direction in Enum.GetValues<Direction>())
        {
            var next = from.Step(direction);
            if (_blocking[next] != Tile.Floor || IsOccupied(next))
            {
                continue;
            }

            var score = (Steps: Vision.Distance(next, to), Line: SquaredDistance(next, to));
            if (score.Steps < best.Steps || (score.Steps == best.Steps && score.Line < best.Line))
            {
                best = score;
                choice = direction;
            }
        }

        return choice;
    }

    private static int SquaredDistance(Position a, Position b) => ((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y));

    private bool CanSee(Creature viewer, Creature seen) =>
        Vision.SightOf(_blocking, viewer.Position, viewer.DarkvisionFeet, Lights()).CanSee(seen.Position);

    /// <summary>
    /// SRD 5.2.1 attack roll: d20 + bonus against AC. A natural 20 always hits and is a Critical Hit (damage dice
    /// rolled twice); a natural 1 always misses. An attacker its target cannot see has Advantage; an attacker that
    /// cannot see its target has Disadvantage; both together cancel. Rolls are drawn in a fixed order from the
    /// run's single generator: the d20s, then the damage dice, then any extra dice for Advantage.
    /// </summary>
    private void ResolveAttack(Creature attacker, Creature target, AttackProfile attack, long tick)
    {
        attacker.UseAction(WorldTick);
        var advantage = !CanSee(target, attacker);
        var disadvantage = !CanSee(attacker, target);
        var mode = (advantage, disadvantage) switch
        {
            (true, false) => RollMode.Advantage,
            (false, true) => RollMode.Disadvantage,
            _ => RollMode.Normal,
        };

        var d20s = mode == RollMode.Normal ? [Roll(20)] : new[] { Roll(20), Roll(20) };
        var d20 = mode switch
        {
            RollMode.Advantage => Math.Max(d20s[0], d20s[1]),
            RollMode.Disadvantage => Math.Min(d20s[0], d20s[1]),
            _ => d20s[0],
        };
        var roll = new AttackRoll(mode, new ValueList<int>(d20s), d20, attack.Bonus);
        var armorClass = target.Stats.ArmorClass;
        var outcome = d20 switch
        {
            20 => AttackOutcome.CriticalHit,
            1 => AttackOutcome.Miss,
            _ when roll.Total >= armorClass => AttackOutcome.Hit,
            _ => AttackOutcome.Miss,
        };

        DamageRoll? damage = null;
        if (outcome != AttackOutcome.Miss)
        {
            damage = RollDamage(attack, critical: outcome == AttackOutcome.CriticalHit, withAdvantage: mode == RollMode.Advantage);
        }

        var killed = damage is not null && target.TakeDamage(damage.Total);
        _events.Add(new AttackResolved(tick, attacker.Id, target.Id, attack.Name, roll, armorClass, outcome, damage, target.HitPoints));
        if (killed)
        {
            Die(target, attacker, tick);
        }
    }

    private DamageRoll RollDamage(AttackProfile attack, bool critical, bool withAdvantage)
    {
        var multiplier = critical ? 2 : 1;
        var dice = new List<Dice> { attack.Damage with { Count = attack.Damage.Count * multiplier } };
        if (withAdvantage && attack.AdvantageDamage is { } extra)
        {
            dice.Add(extra with { Count = extra.Count * multiplier });
        }

        var rolls = new List<int>();
        var total = 0;
        foreach (var expression in dice)
        {
            for (var i = 0; i < expression.Count; i++)
            {
                var rolled = Roll(expression.Sides);
                rolls.Add(rolled);
                total += rolled;
            }

            total += expression.Modifier;
        }

        return new DamageRoll(new ValueList<Dice>(dice), new ValueList<int>(rolls), Math.Max(0, total), attack.DamageType);
    }

    private int Roll(int sides) => _random.NextInt(1, sides + 1);

    /// <summary>
    /// A creature at 0 hit points dies; monsters die outright at 0 HP. The player has no death saves yet in this
    /// slice, so the player's death ends the run.
    /// </summary>
    private void Die(Creature creature, Creature killer, long tick)
    {
        _events.Add(new CreatureDied(tick, creature.Id, killer.Id));
        if (creature == _viewer)
        {
            Ended = true;
            _events.Add(new RunEnded(tick, creature.Id, killer.Id));
            return;
        }

        RefreshTarget();
        EndCombatIfOver(tick);
    }
}
