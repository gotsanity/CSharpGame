using Game.Core;

namespace Game.Tests.Simulation;

/// <summary>Attack rolls, damage, and the action cooldown.</summary>
public class AttackTests
{
    private static readonly CreatureId Player = new(1);
    private static readonly CreatureId Monster = new(2);

    /// <summary>The player and a dummy side by side, both able to see each other by the player's torch.</summary>
    private static readonly RunSetup SideBySide = Layouts.Parse(
        Layouts.WithTorch,
        Fighters.As(Fighters.Dummy),
        "#####",
        "#@c.#",
        "#####");

    private static AttackResolved FirstAttack(ulong seed, RunSetup setup, bool playerAttacks = true)
    {
        var run = Fighters.Create(seed, setup);
        if (playerAttacks)
        {
            run.Submit(new AttackCommand(0, Player));
        }

        // The player's attack opens the fight at once; a monster that starts it waits out its initiative first.
        run.Advance(playerAttacks ? 1 : Run.TicksPerRound + 1);
        return run.EventsOf<AttackResolved>().First();
    }

    [Fact]
    public void An_attack_event_carries_the_roll_against_AC_and_a_hit_reduces_the_target_HP_by_its_damage()
    {
        var seed = Fighters.FirstSeed(s => FirstAttack(s, SideBySide).Outcome == AttackOutcome.Hit);
        var run = Fighters.Create(seed, SideBySide);

        run.Submit(new AttackCommand(0, Player));
        run.Advance(1);

        var attack = Assert.Single(run.EventsOf<AttackResolved>());
        Assert.Equal((0L, Player, Monster, "Longsword"), (attack.Tick, attack.Attacker, attack.Target, attack.Attack));
        Assert.Equal(RollMode.Normal, attack.Roll.Mode);
        Assert.Equal([attack.Roll.D20], attack.Roll.D20s);
        Assert.InRange(attack.Roll.D20, 2, 19);
        Assert.Equal(Fighters.PlayerAttackBonus, attack.Roll.Modifier);
        Assert.Equal(attack.Roll.D20 + 5, attack.Roll.Total);
        Assert.Equal(12, attack.ArmorClass);
        Assert.True(attack.Roll.Total >= 12);
        Assert.True(attack.Hit);

        // Longsword: 1d8 + 3 Slashing (Strength 17).
        var damage = attack.Damage!;
        Assert.Equal([new Dice(1, 8, 3)], damage.Dice);
        Assert.InRange(Assert.Single(damage.Rolls), 1, 8);
        Assert.Equal(damage.Rolls[0] + 3, damage.Total);
        Assert.Equal(DamageType.Slashing, damage.Type);
        Assert.Equal(100 - damage.Total, attack.TargetHitPoints);
        Assert.Equal(100 - damage.Total, run.Snapshot().Creature(2).HitPoints);
    }

    [Fact]
    public void A_total_equal_to_the_AC_hits()
    {
        // AC 12 against +5: a d20 of 7 totals exactly 12.
        var attack = FirstAttack(Fighters.FirstSeed(s => FirstAttack(s, SideBySide).Roll.D20 == 7), SideBySide);

        Assert.Equal(12, attack.Roll.Total);
        Assert.Equal(AttackOutcome.Hit, attack.Outcome);
    }

    [Fact]
    public void A_miss_deals_no_damage()
    {
        var seed = Fighters.FirstSeed(s => FirstAttack(s, SideBySide).Outcome == AttackOutcome.Miss);
        var run = Fighters.Create(seed, SideBySide);

        run.Submit(new AttackCommand(0, Player));
        run.Advance(1);

        var attack = Assert.Single(run.EventsOf<AttackResolved>());
        Assert.True(attack.Roll.D20 == 1 || attack.Roll.Total < 12);
        Assert.Null(attack.Damage);
        Assert.Equal(100, attack.TargetHitPoints);
        Assert.Equal(100, run.Snapshot().Creature(2).HitPoints);
    }

    [Fact]
    public void A_natural_20_is_a_critical_hit_that_rolls_the_damage_dice_twice()
    {
        var attack = FirstAttack(Fighters.FirstSeed(s => FirstAttack(s, SideBySide).Roll.D20 == 20), SideBySide);

        Assert.Equal(AttackOutcome.CriticalHit, attack.Outcome);
        Assert.Equal([new Dice(2, 8, 3)], attack.Damage!.Dice);
        Assert.Equal(2, attack.Damage.Rolls.Count);
        Assert.Equal(attack.Damage.Rolls.Sum() + 3, attack.Damage.Total);
    }

    [Fact]
    public void A_natural_1_misses_whatever_the_bonus()
    {
        // The crusher's +20 beats the player's AC 18 on any roll but a 1.
        var setup = Layouts.Parse(Layouts.WithTorch, Fighters.As(Fighters.Ogreish), "#####", "#@c.#", "#####");

        var attack = FirstAttack(Fighters.FirstSeed(s => FirstAttack(s, setup, playerAttacks: false).Roll.D20 == 1), setup, playerAttacks: false);

        Assert.Equal(Monster, attack.Attacker);
        Assert.Equal(21, attack.Roll.Total);
        Assert.Equal(AttackOutcome.Miss, attack.Outcome);
    }

    [Fact]
    public void The_same_seed_and_commands_roll_the_same_attacks()
    {
        static IReadOnlyList<GameEvent> Fight()
        {
            var run = Fighters.Create(99, SideBySide);
            for (var tick = 0; tick < 600; tick += 60)
            {
                run.Submit(new AttackCommand(tick, Player));
            }

            run.Advance(600);
            return run.Events;
        }

        Assert.Equal(Fight(), Fight());
        Assert.Equal(10, Fight().OfType<AttackResolved>().Count());
    }

    [Fact]
    public void After_attacking_the_action_is_unavailable_for_60_ticks_and_available_again_on_the_60th()
    {
        var run = Fighters.Create(1, SideBySide);

        run.Submit(new AttackCommand(0, Player));
        run.Advance(1);
        Assert.Equal(59, run.Snapshot().Player.ActionCooldownTicks);

        run.Submit(new AttackCommand(30, Player));
        run.Submit(new AttackCommand(59, Player));
        run.Submit(new AttackCommand(60, Player));
        run.Advance(60);

        Assert.Equal([0L, 60L], run.EventsOf<AttackResolved>().Select(a => a.Tick));
        Assert.Equal(
            [
                new ActionRejected(30, Player, ActionRejection.OnCooldown, 30),
                new ActionRejected(59, Player, ActionRejection.OnCooldown, 1),
            ],
            run.EventsOf<ActionRejected>());
        Assert.Equal(59, run.Snapshot().Player.ActionCooldownTicks);
    }

    [Fact]
    public void A_rejected_attack_leaves_the_cooldown_as_it_was()
    {
        var run = Fighters.Create(1, SideBySide);

        run.Submit(new AttackCommand(0, Player));
        run.Submit(new AttackCommand(1, Player));
        run.Advance(2);

        Assert.Equal(58, run.Snapshot().Player.ActionCooldownTicks);
    }

    [Fact]
    public void The_cooldown_runs_in_world_time_so_it_waits_while_the_world_is_paused()
    {
        var run = Fighters.Create(1, SideBySide);

        run.Submit(new AttackCommand(0, Player));
        run.Submit(new TogglePauseCommand(10));
        run.Submit(new TogglePauseCommand(40));
        run.Submit(new AttackCommand(60, Player));
        run.Submit(new AttackCommand(90, Player));
        run.Advance(91);

        Assert.Equal([0L, 90L], run.EventsOf<AttackResolved>().Select(a => a.Tick));
        Assert.Equal(new ActionRejected(60, Player, ActionRejection.OnCooldown, 30), Assert.Single(run.EventsOf<ActionRejected>()));
    }

    [Fact]
    public void An_attack_while_paused_is_rejected()
    {
        var run = Fighters.Create(1, SideBySide);

        run.Submit(new TogglePauseCommand(0));
        run.Submit(new AttackCommand(1, Player));
        run.Advance(2);

        Assert.Equal(new ActionRejected(1, Player, ActionRejection.Paused), Assert.Single(run.EventsOf<ActionRejected>()));
        Assert.Empty(run.EventsOf<AttackResolved>());
    }

    [Fact]
    public void An_attack_on_a_target_beyond_reach_is_rejected_and_uses_no_action()
    {
        var run = Fighters.Create(1, Layouts.Parse(Layouts.WithTorch, Fighters.As(Fighters.Dummy), "#######", "#@..c.#", "#######"));

        run.Submit(new AttackCommand(0, Player));
        run.Advance(1);

        Assert.Equal(new ActionRejected(0, Player, ActionRejection.OutOfReach), Assert.Single(run.EventsOf<ActionRejected>()));
        // The dummy noticed the player, so the fight is on, but the player's action is only as far off as initiative put it.
        var initiative = run.EventsOf<InitiativeRolled>().Single(i => i.Creature == Player);
        Assert.Equal(Math.Max(0, initiative.CooldownTicks - 1), run.Snapshot().Player.ActionCooldownTicks);
    }

    [Fact]
    public void An_attack_with_no_target_is_rejected()
    {
        var run = Fighters.Create(1, Layouts.Parse(Layouts.WithTorch, "#####", "#@..#", "#####"));

        run.Submit(new AttackCommand(0, Player));
        run.Advance(1);

        Assert.Equal(new ActionRejected(0, Player, ActionRejection.NoTarget), Assert.Single(run.EventsOf<ActionRejected>()));
    }

    [Fact]
    public void An_attacker_with_no_attack_is_rejected_for_that_even_with_a_target()
    {
        // The dummy has no attacks; next to the player, it notices them and takes them as its target.
        var run = Fighters.Create(1, SideBySide);
        run.Advance(1);

        run.Submit(new AttackCommand(1, Monster));
        run.Advance(1);

        Assert.Equal(Player, run.Snapshot().Creature(2).Target);
        Assert.Equal(new ActionRejected(1, Monster, ActionRejection.NoAttack), Assert.Single(run.EventsOf<ActionRejected>()));
    }

    [Fact]
    public void The_player_fights_with_the_default_loadout_from_the_content()
    {
        var player = Fighters.Create(1, SideBySide).Snapshot().Player;

        // Chain Mail 16 + Shield 2; 10 + Constitution 14's +2.
        Assert.Equal((Fighters.PlayerArmorClass, Fighters.PlayerHitPoints, Fighters.PlayerHitPoints), (player.ArmorClass, player.HitPoints, player.MaxHitPoints));
    }

    [Fact]
    public void Without_gear_in_the_content_the_player_fights_unarmored_with_an_Unarmed_Strike()
    {
        var run = Run.Create(1, SideBySide);

        run.Submit(new AttackCommand(0, Player));
        run.Advance(1);

        // AC 10 + Dexterity 14's +2; Unarmed Strike +5 to hit for 1 + Strength 17's +3.
        Assert.Equal(12, run.Snapshot().Player.ArmorClass);
        var attack = Assert.Single(run.EventsOf<AttackResolved>());
        Assert.Equal(("Unarmed Strike", 5), (attack.Attack, attack.Roll.Modifier));
        Assert.True(attack.Damage is null || attack.Damage.Total == 4 || attack.Outcome == AttackOutcome.CriticalHit);
    }
}
