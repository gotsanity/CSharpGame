using Game.Core;

namespace Game.Tests.Simulation;

/// <summary>Initiative, surprise, the bonus action, and the order of actions that land on the same tick.</summary>
public class InitiativeTests
{
    private static readonly CreatureId Player = new(1);
    private static readonly CreatureId Monster = new(2);

    /// <summary>The player and a biter side by side, both able to see each other by the player's torch.</summary>
    private static readonly RunSetup SideBySide = Layouts.Parse(
        Layouts.WithTorch,
        Fighters.As(Fighters.Biter),
        "#####",
        "#@c.#",
        "#####");

    private static InitiativeRolled Rolled(Run run, CreatureId creature) => run.EventsOf<InitiativeRolled>().Single(i => i.Creature == creature);

    /// <summary>The first seed for which the fight in <paramref name="setup"/> starts with the player's initiative above (or below) the monster's.</summary>
    private static ulong SeedWhere(RunSetup setup, bool playerFirst) => Fighters.FirstSeed(s =>
    {
        var trial = Fighters.Create(s, setup);
        trial.Advance(1);
        var (player, monster) = (Rolled(trial, Player).Total, Rolled(trial, Monster).Total);
        return playerFirst ? player > monster : player < monster;
    });

    [Fact]
    public void Combat_starts_when_a_monster_notices_the_player_and_each_combatant_rolls_d20_plus_its_Dexterity_modifier()
    {
        var run = Fighters.Create(3, SideBySide);

        run.Advance(1);

        Assert.Equal(new CombatStarted(0), Assert.Single(run.EventsOf<CombatStarted>()));
        var player = Rolled(run, Player);
        var monster = Rolled(run, Monster);
        // The default loadout's Dexterity 14 gives +2; the biter's Dexterity 10 gives +0.
        Assert.Equal((0L, 2, RollMode.Normal, false), (player.Tick, player.Modifier, player.Mode, player.Surprised));
        Assert.Equal((0L, 0, RollMode.Normal, false), (monster.Tick, monster.Modifier, monster.Mode, monster.Surprised));
        Assert.InRange(player.D20, 1, 20);
        Assert.Equal([player.D20], player.D20s);
        Assert.Equal(player.D20 + 2, player.Total);

        // The notice comes first, then the start of combat, then the rolls in the order the combatants act.
        var order = run.Events.Where(e => e is CreatureNoticed or CombatStarted or InitiativeRolled).ToList();
        Assert.IsType<CreatureNoticed>(order[0]);
        Assert.IsType<CombatStarted>(order[1]);
        Assert.Equal(
            new[] { player, monster }.OrderByDescending(i => i.Total).ThenByDescending(i => i.Modifier).Select(i => i.Creature),
            order.Skip(2).Cast<InitiativeRolled>().Select(i => i.Creature));
    }

    [Theory]
    [InlineData(1, 57)]
    [InlineData(10, 30)]
    [InlineData(15, 15)]
    [InlineData(20, 0)]
    public void Each_point_of_initiative_is_three_ticks_of_the_first_action_cooldown_already_done(int total, int cooldown)
    {
        // The dummy has no attack, so nothing it does resets the cooldown its initiative gave it.
        var setup = Layouts.Parse(Layouts.WithTorch, Fighters.As(Fighters.Dummy), "#####", "#@c.#", "#####");
        var seed = Fighters.FirstSeed(s =>
        {
            var trial = Fighters.Create(s, setup);
            trial.Advance(1);
            return Rolled(trial, Monster).Total == total;
        });
        var run = Fighters.Create(seed, setup);

        run.Advance(1);

        Assert.Equal(cooldown, Rolled(run, Monster).CooldownTicks);
        Assert.Equal(Math.Max(0, cooldown - 1), run.Snapshot().Creature(2).ActionCooldownTicks);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_higher_initiative_has_its_first_action_ready_sooner(bool playerFirst)
    {
        var seed = SeedWhere(SideBySide, playerFirst);
        var run = Fighters.Create(seed, SideBySide);
        run.Advance(1);
        var player = Rolled(run, Player);
        var monster = Rolled(run, Monster);

        // The player tries to attack on the tick before its action is ready, then on the tick it is.
        if (player.CooldownTicks > 0)
        {
            run.Submit(new AttackCommand(player.CooldownTicks - 1, Player));
        }

        run.Submit(new AttackCommand(player.CooldownTicks, Player));
        run.Advance(Run.TicksPerRound);

        Assert.True(playerFirst ? player.CooldownTicks < monster.CooldownTicks : player.CooldownTicks > monster.CooldownTicks);
        var firstAttacks = run.EventsOf<AttackResolved>().GroupBy(a => a.Attacker).ToDictionary(g => g.Key, g => g.First().Tick);
        Assert.Equal(player.CooldownTicks, firstAttacks[Player]);
        Assert.Equal(monster.CooldownTicks, firstAttacks[Monster]);
        if (player.CooldownTicks > 0)
        {
            Assert.Contains(new ActionRejected(player.CooldownTicks - 1, Player, ActionRejection.OnCooldown, 1), run.Events);
        }
    }

    [Fact]
    public void A_player_noticed_by_a_monster_it_cannot_see_is_surprised_and_its_first_action_cooldown_starts_full()
    {
        // The biter sees the player by darkvision; the player, with no light, cannot see the biter.
        var run = Fighters.Create(3, Layouts.Parse(Layouts.InTheDark, Fighters.As(Fighters.Biter, darkvisionFeet: 60), "######", "#@..c#", "######"));

        run.Advance(1);

        var player = Rolled(run, Player);
        Assert.True(player.Surprised);
        Assert.Equal(Run.TicksPerRound, player.CooldownTicks);
        Assert.Equal(RollMode.Disadvantage, player.Mode);
        Assert.Equal(2, player.D20s.Count);
        Assert.Equal(player.D20s.Min(), player.D20);
        Assert.Equal(Run.TicksPerRound - 1, run.Snapshot().Player.ActionCooldownTicks);
        Assert.False(Rolled(run, Monster).Surprised);
    }

    [Fact]
    public void A_monster_the_player_strikes_before_it_can_perceive_them_is_surprised_and_waits_a_full_round()
    {
        // With a reach longsword the player, seeing by darkvision, strikes a biter two tiles off in the dark that
        // cannot see them and is too far to hear them. The opening attack lands at once.
        var reachGear = new ContentCatalog(
            [],
            Fighters.Gear.Weapons.Select(w => w.Id == "longsword" ? w with { Properties = w.Properties | WeaponProperties.Reach } : w),
            Fighters.Gear.Armor);
        var setup = Layouts.Parse(Layouts.InTheDark with { DarkvisionFeet = 60 }, Fighters.As(Fighters.Biter), "######", "#@.c.#", "######");
        var run = Run.Create(4, setup, reachGear);

        run.Submit(new AttackCommand(0, Player));
        run.Advance(1);

        Assert.Equal(new CombatStarted(0), Assert.Single(run.EventsOf<CombatStarted>()));
        Assert.Equal(Player, run.EventsOf<AttackResolved>().Single().Attacker);
        var monster = Rolled(run, Monster);
        Assert.True(monster.Surprised);
        Assert.Equal(RollMode.Disadvantage, monster.Mode);
        Assert.Equal(Run.TicksPerRound, monster.CooldownTicks);
        Assert.False(Rolled(run, Player).Surprised);
        // The opening attack used the player's action, so its real wait is the whole round, whatever it rolled.
        Assert.Equal(Run.TicksPerRound, Rolled(run, Player).CooldownTicks);

        // It closes in at once but cannot bite until a whole round after the ambush.
        run.Advance(Run.TicksPerRound);
        Assert.Equal(Run.TicksPerRound, run.EventsOf<AttackResolved>().First(a => a.Attacker == Monster).Tick);
    }

    [Fact]
    public void The_bonus_action_has_its_own_cooldown_and_using_one_never_delays_the_other()
    {
        var setup = Layouts.Parse(Layouts.WithTorch, Fighters.As(Fighters.Dummy), "#####", "#@c.#", "#####");
        var run = Fighters.Create(1, setup);

        // Both on the same tick: neither stands in the other's way.
        run.Submit(new AttackCommand(0, Player));
        run.Submit(new CunningActionCommand(0, Player, CunningAction.Dash));
        run.Advance(1);
        Assert.Equal((59, 59), (run.Snapshot().Player.ActionCooldownTicks, run.Snapshot().Player.BonusActionCooldownTicks));

        // Out of step: the bonus action again at 30 is refused on its own clock; the action is ready again at 60 regardless.
        run.Submit(new CunningActionCommand(30, Player, CunningAction.Hide));
        run.Submit(new CunningActionCommand(60, Player, CunningAction.Disengage));
        run.Submit(new AttackCommand(90, Player));
        run.Submit(new CunningActionCommand(100, Player, CunningAction.Dash));
        run.Advance(100);

        Assert.Equal(
            [
                new BonusActionUsed(0, Player, "Cunning Action (Dash)"),
                new BonusActionUsed(60, Player, "Cunning Action (Disengage)"),
            ],
            run.EventsOf<BonusActionUsed>());
        Assert.Equal(
            [new ActionRejected(30, Player, ActionRejection.BonusActionOnCooldown, 30), new ActionRejected(100, Player, ActionRejection.BonusActionOnCooldown, 20)],
            run.EventsOf<ActionRejected>());
        Assert.Equal([0L, 90L], run.EventsOf<AttackResolved>().Select(a => a.Tick));
        Assert.Equal((49, 19), (run.Snapshot().Player.ActionCooldownTicks, run.Snapshot().Player.BonusActionCooldownTicks));
    }

    [Fact]
    public void A_bonus_action_is_refused_while_the_world_is_paused()
    {
        var run = Fighters.Create(1, Layouts.Parse(Layouts.WithTorch, "#####", "#@..#", "#####"));

        run.Submit(new TogglePauseCommand(0));
        run.Submit(new CunningActionCommand(0, Player, CunningAction.Dash));
        run.Advance(1);

        Assert.Equal(new ActionRejected(0, Player, ActionRejection.Paused), Assert.Single(run.EventsOf<ActionRejected>()));
        Assert.Equal(0, run.Snapshot().Player.BonusActionCooldownTicks);
    }

    public static TheoryData<string> Orders => new() { "player first", "monster first", "tie" };

    [Theory]
    [MemberData(nameof(Orders))]
    public void Actions_landing_on_the_same_tick_resolve_in_initiative_order_and_replay_the_same(string order)
    {
        var seed = Fighters.FirstSeed(s =>
        {
            var trial = Fighters.Create(s, SideBySide);
            trial.Advance(1);
            var (player, monster) = (Rolled(trial, Player).Total, Rolled(trial, Monster).Total);
            return order switch
            {
                "player first" => player > monster,
                "monster first" => player < monster,
                _ => player == monster,
            };
        });
        var run = Fighters.Create(seed, SideBySide);
        run.Advance(1);

        // The biter bites again a round after its first bite; the player's action is long ready by then, and it attacks on that tick too.
        var both = Rolled(run, Monster).CooldownTicks + Run.TicksPerRound;
        run.Submit(new AttackCommand(both, Player));
        run.Advance(both);

        var onThatTick = run.EventsOf<AttackResolved>().Where(a => a.Tick == both).Select(a => a.Attacker).ToList();
        // A tie goes to the higher Dexterity modifier: the player's +2 against the biter's +0.
        Assert.Equal(order == "monster first" ? [Monster, Player] : [Player, Monster], onThatTick);

        var replayed = Run.Replay(run.Record(), Fighters.Gear);
        Assert.Equal(run.Events, replayed.Events);
        Assert.Equal(run.Snapshot(), replayed.Snapshot());
    }

    [Fact]
    public void A_monster_told_to_attack_on_its_ready_tick_still_attacks_only_once()
    {
        var run = Fighters.Create(3, SideBySide);
        run.Advance(1);
        var ready = Rolled(run, Monster).CooldownTicks;

        // Its own behavior would bite on that tick anyway; the command must not make it a second bite.
        Assert.True(ready > 0, "pick a seed where the biter is not ready at once");
        run.Submit(new AttackCommand(ready, Monster));
        run.Advance(ready);

        Assert.Equal(ready, Assert.Single(run.EventsOf<AttackResolved>(), a => a.Attacker == Monster).Tick);
        Assert.Equal(Run.TicksPerRound - 1, run.Snapshot().Creature(2).ActionCooldownTicks);
    }

    [Fact]
    public void Pausing_on_the_tick_of_an_attack_does_not_let_it_jump_ahead_of_a_higher_initiative()
    {
        var seed = SeedWhere(SideBySide, playerFirst: false);
        var run = Fighters.Create(seed, SideBySide);
        run.Advance(1);
        var both = Rolled(run, Monster).CooldownTicks + Run.TicksPerRound;

        // The player attacks and pauses in the same real tick the biter would bite; the world resumes 5 ticks later.
        run.Submit(new AttackCommand(both, Player));
        run.Submit(new TogglePauseCommand(both));
        run.Submit(new TogglePauseCommand(both + 5));
        run.Advance(both + 5);

        var last = run.EventsOf<AttackResolved>().TakeLast(2).ToList();
        Assert.Equal([Monster, Player], last.Select(a => a.Attacker));
        Assert.All(last, a => Assert.Equal(both + 5, a.Tick));
        Assert.DoesNotContain(run.EventsOf<AttackResolved>(), a => a.Tick == both);
    }

    [Fact]
    public void An_attack_that_would_land_after_the_player_dies_in_the_same_tick_never_happens_and_spends_nothing()
    {
        // Two crushers flank the player, and any hit kills. Pick a seed where they tie on initiative, so both are
        // ready on the same tick, and the first (lower id) does not roll a 1.
        var setup = Layouts.Parse(Layouts.WithTorch, Fighters.As(Fighters.Ogreish), "#####", "#c@c#", "#####");
        var seed = Fighters.FirstSeed(s =>
        {
            var trial = Fighters.Create(s, setup);
            trial.Advance(Run.TicksPerRound + 1);
            var rolls = trial.EventsOf<InitiativeRolled>().Where(i => i.Creature != Player).ToList();
            return rolls[0].Total == rolls[1].Total && trial.EventsOf<RunEnded>().Any(e => e.Killer == new CreatureId(2));
        });
        var run = Fighters.Create(seed, setup);

        run.Advance(Run.TicksPerRound + 1);

        var killed = run.EventsOf<RunEnded>().Single();
        Assert.Equal(new CreatureId(2), Assert.Single(run.EventsOf<AttackResolved>()).Attacker);
        Assert.Equal(new CreatureId(2), killed.Killer);
        Assert.Equal(0, run.Snapshot().Creature(3).ActionCooldownTicks);
    }

    [Fact]
    public void Taking_the_stairs_ends_combat_and_an_attack_queued_that_tick_finds_no_target_and_spends_nothing()
    {
        // A pebble-thrower that barely hurts follows the player to the stairs of a generated floor.
        var pebbler = Fighters.Monster("pebbler", armorClass: 10, hitPoints: 100,
            new MonsterAttack("Pebble", AttackKind.Melee, 0, 5, null, new Dice(1, 1, 0), DamageType.Bludgeoning, null));
        var content = new ContentCatalog([pebbler], Fighters.Gear.Weapons, Fighters.Gear.Armor);
        Run? OnTheStairsBesideIt(ulong seed)
        {
            var run = Run.Create(seed, setup: null, content);
            try
            {
                Walker.WalkTo(run, run.Snapshot().Stairs!.Value);
            }
            catch (Exception)
            {
                return null;
            }

            for (var wait = 0; wait < 300; wait++)
            {
                var snapshot = run.Snapshot();
                if (snapshot.Player.Initiative is not null && snapshot.Player.ActionCooldownTicks == 0
                    && snapshot.Target is { } target && Math.Max(Math.Abs(target.Position.X - snapshot.Player.Position.X), Math.Abs(target.Position.Y - snapshot.Player.Position.Y)) == 1)
                {
                    return run;
                }

                run.Advance(1);
            }

            return null;
        }

        var run = OnTheStairsBesideIt(Fighters.FirstSeed(s => s < 40 && OnTheStairsBesideIt(s) is not null))!;
        var tick = run.Snapshot().Tick;

        run.Submit(new AttackCommand(tick, Player));
        run.Submit(new TakeStairsCommand(tick, Player));
        run.Advance(1);

        Assert.Contains(new CombatEnded(tick), run.Events);
        Assert.Equal(new ActionRejected(tick, Player, ActionRejection.NoTarget), run.EventsOf<ActionRejected>().Last());
        Assert.DoesNotContain(run.EventsOf<AttackResolved>(), a => a.Tick == tick);
        Assert.Equal(0, run.Snapshot().Player.ActionCooldownTicks);
        Assert.Null(run.Snapshot().Player.Initiative);
    }

    [Fact]
    public void Only_the_player_can_use_Cunning_Action_for_now()
    {
        var run = Fighters.Create(1, SideBySide);

        Assert.Throws<ArgumentException>(() => run.Submit(new CunningActionCommand(0, Monster, CunningAction.Dash)));
    }

    [Fact]
    public void Combat_ends_when_the_last_hostile_hunting_the_player_dies_and_initiative_is_forgotten()
    {
        var fragile = Fighters.Monster("fragile", armorClass: 1, hitPoints: 1, attack: null);
        var setup = Layouts.Parse(Layouts.WithTorch, Fighters.As(fragile), "#####", "#@c.#", "#####");
        var seed = Fighters.FirstSeed(s =>
        {
            var trial = Fighters.Create(s, setup);
            trial.Submit(new AttackCommand(0, Player));
            trial.Advance(1);
            return trial.EventsOf<CreatureDied>().Any();
        });
        var run = Fighters.Create(seed, setup);

        run.Submit(new AttackCommand(0, Player));
        run.Advance(101);

        Assert.Equal(new CombatEnded(0), Assert.Single(run.EventsOf<CombatEnded>()));
        Assert.Single(run.EventsOf<CombatStarted>());
        Assert.Null(run.Snapshot().Player.Initiative);
    }

    [Fact]
    public void A_monster_that_notices_the_player_during_a_fight_joins_it_with_its_own_initiative()
    {
        // The first biter sees the player by torchlight at once; the second, round the corner, only notices the
        // player once the player walks into its view.
        var setup = Layouts.Parse(
            Layouts.WithTorch,
            Fighters.As(Fighters.Biter),
            "##############",
            "#@...........#",
            "#c##########.#",
            "############c#",
            "##############");
        var run = Fighters.Create(2, setup);
        run.Advance(1);
        Assert.Equal([Player, Monster], run.EventsOf<InitiativeRolled>().Select(i => i.Creature).OrderBy(c => c.Value));
        Assert.NotNull(run.Snapshot().Player.Initiative);

        run.Submit(new MoveCommand(1, Player, Direction.East));
        run.Advance(300);

        Assert.Single(run.EventsOf<CombatStarted>());
        var late = run.EventsOf<InitiativeRolled>().Single(i => i.Creature == new CreatureId(3));
        Assert.True(late.Tick > 0);
        Assert.False(late.Surprised);
        Assert.Contains(new CreatureNoticed(late.Tick, new CreatureId(3), Player), run.Events);
    }
}
