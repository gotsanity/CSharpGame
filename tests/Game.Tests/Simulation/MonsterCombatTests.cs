using Game.Core;

namespace Game.Tests.Simulation;

/// <summary>A monster hunting the player, and what happens when someone dies.</summary>
public class MonsterCombatTests
{
    private static readonly CreatureId Player = new(1);
    private static readonly CreatureId Monster = new(2);

    private static int Gap(RunSnapshot snapshot) => Math.Max(
        Math.Abs(snapshot.Player.Position.X - snapshot.Creature(2).Position.X),
        Math.Abs(snapshot.Player.Position.Y - snapshot.Creature(2).Position.Y));

    [Fact]
    public void A_monster_approaches_the_player_and_attacks_when_adjacent_respecting_its_own_cooldown()
    {
        var run = Fighters.Create(3, Layouts.Parse(
            Layouts.WithTorch,
            Fighters.As(Fighters.Biter),
            "############",
            "#..........#",
            "#.@.....c..#",
            "#..........#",
            "############"));
        Assert.Equal(6, Gap(run.Snapshot()));

        while (!run.EventsOf<AttackResolved>().Any())
        {
            run.Advance(1);
            Assert.True(run.Snapshot().Tick < 200, "the monster never attacked");
        }

        var first = run.EventsOf<AttackResolved>().Single();
        Assert.Equal((Monster, Player, "Bite"), (first.Attacker, first.Target, first.Attack));
        Assert.Equal(1, Gap(run.Snapshot()));
        Assert.Contains(new CreatureNoticed(0, Monster, Player), run.Events);
        Assert.True(run.EventsOf<CreatureMoved>().Count(m => m.Creature == Monster) >= 5);

        run.Advance(150);

        Assert.Equal(
            [first.Tick, first.Tick + 60, first.Tick + 120],
            run.EventsOf<AttackResolved>().Where(a => a.Attacker == Monster).Select(a => a.Tick));
    }

    [Fact]
    public void A_monster_that_cannot_see_the_player_and_is_not_next_to_them_does_not_notice_them()
    {
        var run = Fighters.Create(3, Layouts.Parse(
            Layouts.InTheDark,
            Fighters.As(Fighters.Biter),
            "########",
            "#@....c#",
            "########"));

        run.Advance(120);

        Assert.Empty(run.EventsOf<CreatureNoticed>());
        Assert.Equal(5, Gap(run.Snapshot()));
    }

    [Fact]
    public void A_monster_does_not_walk_through_the_player_and_the_player_does_not_walk_through_it()
    {
        var run = Fighters.Create(3, Layouts.Parse(
            Layouts.WithTorch,
            Fighters.As(Fighters.Dummy),
            "#######",
            "#@.c..#",
            "#######"));

        run.Submit(new MoveCommand(0, Player, Direction.East));
        run.Advance(60);

        Assert.Equal(1, Gap(run.Snapshot()));
        Assert.Contains(run.EventsOf<CreatureBlocked>(), b => b.Creature == Player);
    }

    [Fact]
    public void A_monster_at_0_HP_dies_stops_acting_and_leaves_the_map()
    {
        var fragile = Fighters.Monster("fragile", armorClass: 1, hitPoints: 1,
            new MonsterAttack("Bite", AttackKind.Melee, 3, 5, null, new Dice(1, 4, 0), DamageType.Piercing, null));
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
        run.Advance(300);

        Assert.Equal(new CreatureDied(0, Monster, Player), Assert.Single(run.EventsOf<CreatureDied>()));
        Assert.DoesNotContain(run.EventsOf<AttackResolved>(), a => a.Attacker == Monster);
        var dead = run.Snapshot().Creature(2);
        Assert.True(dead.IsDead);
        Assert.Equal(0, dead.HitPoints);
        Assert.Empty(run.Snapshot().VisibleCreatures);
        Assert.False(run.Snapshot().Ended);
    }

    [Fact]
    public void The_player_at_0_HP_dies_and_the_run_ends_with_a_death_event()
    {
        var setup = Layouts.Parse(Layouts.WithTorch, Fighters.As(Fighters.Ogreish), "#####", "#@c.#", "#####");
        var run = Fighters.Create(5, setup);

        run.Advance(600);

        var killed = run.EventsOf<AttackResolved>().Last();
        Assert.Equal((Monster, Player, 0), (killed.Attacker, killed.Target, killed.TargetHitPoints));
        Assert.Equal(new CreatureDied(killed.Tick, Player, Monster), Assert.Single(run.EventsOf<CreatureDied>()));
        Assert.Equal(new RunEnded(killed.Tick, Player, Monster), Assert.Single(run.EventsOf<RunEnded>()));
        Assert.Equal(run.Events[^1], run.EventsOf<RunEnded>().Single());

        var snapshot = run.Snapshot();
        Assert.True(snapshot.Ended);
        Assert.True(snapshot.Player.IsDead);
        Assert.Equal(0, snapshot.Player.HitPoints);
        Assert.Equal(5UL, snapshot.Seed);
    }

    [Fact]
    public void After_the_run_ends_the_world_stops_and_further_commands_are_dropped()
    {
        var run = Fighters.Create(5, Layouts.Parse(Layouts.WithTorch, Fighters.As(Fighters.Ogreish), "#####", "#@c.#", "#####"));
        run.Advance(600);
        var ended = run.Snapshot();
        var events = run.Events.Count;
        var recorded = run.Record().Commands.Count;

        run.Submit(new AttackCommand(ended.Tick, Player));
        run.Submit(new MoveCommand(ended.Tick, new CreatureId(2), Direction.North));
        run.Submit(new TogglePauseCommand(ended.Tick + 1));
        run.Advance(100);

        Assert.Equal(ended with { Tick = ended.Tick + 100 }, run.Snapshot());
        Assert.Equal(events, run.Events.Count);
        Assert.Equal(recorded, run.Record().Commands.Count);
    }

    [Fact]
    public void Nothing_else_happens_in_the_tick_the_player_dies()
    {
        var run = Fighters.Create(5, Layouts.Parse(Layouts.WithTorch, Fighters.As(Fighters.Ogreish), "#####", "#@c.#", "#####"));
        var torch = run.Snapshot().Player.TorchTicksLeft;

        run.Advance(600);

        // The torch burned on every world tick before the fatal one, and the fatal tick itself went no further.
        var killed = run.EventsOf<RunEnded>().Single();
        Assert.Equal(torch - killed.Tick, run.Snapshot().Player.TorchTicksLeft);
        Assert.Equal(killed.Tick, run.Snapshot().WorldTick);
    }

    [Fact]
    public void A_command_for_a_creature_that_died_before_its_tick_does_nothing_but_say_so()
    {
        var fragile = Fighters.Monster("fragile", armorClass: 1, hitPoints: 1, attack: null);
        var setup = Layouts.Parse(Layouts.WithTorch, Fighters.As(fragile), "######", "#@c..#", "######");
        var seed = Fighters.FirstSeed(s =>
        {
            var trial = Fighters.Create(s, setup);
            trial.Submit(new AttackCommand(0, Player));
            trial.Advance(1);
            return trial.EventsOf<CreatureDied>().Any();
        });
        var run = Fighters.Create(seed, setup);

        // Both are submitted while the monster is alive; it dies at tick 0.
        run.Submit(new AttackCommand(0, Player));
        run.Submit(new MoveCommand(5, Monster, Direction.East));
        run.Advance(10);
        run.Submit(new CycleTargetCommand(10, Monster));
        run.Advance(1);

        Assert.Equal(
            [new CommandIgnored(5, Monster, IgnoredBecause.CreatureGone), new CommandIgnored(10, Monster, IgnoredBecause.CreatureGone)],
            run.EventsOf<CommandIgnored>());
        Assert.Equal(new Position(2, 1), run.Snapshot().Creature(2).Position);
    }

    [Fact]
    public void A_command_naming_an_id_never_issued_is_still_rejected_on_submit()
    {
        var run = Fighters.Create(1, Layouts.Parse(Layouts.WithTorch, "#####", "#@..#", "#####"));

        Assert.Throws<ArgumentException>(() => run.Submit(new AttackCommand(0, new CreatureId(2))));
    }

    [Fact]
    public void A_fight_to_the_death_replays_exactly_from_its_record()
    {
        var setup = Layouts.Parse(Layouts.WithTorch, Fighters.As(Fighters.Biter), "#######", "#@...c#", "#######");
        var live = Fighters.Create(8, setup);
        for (var tick = 0; tick < 3000; tick += 60)
        {
            live.Submit(new AttackCommand(tick, Player));
        }

        live.Submit(new MoveCommand(3000, Monster, Direction.West));
        live.Advance(3001);
        Assert.NotEmpty(live.EventsOf<CreatureDied>());

        var replayed = Run.Replay(live.Record(), Fighters.Gear);

        Assert.Equal(live.Events, replayed.Events);
        Assert.Equal(live.Snapshot(), replayed.Snapshot());
    }
}
