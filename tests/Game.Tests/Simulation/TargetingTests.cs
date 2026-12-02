using Game.Core;

namespace Game.Tests.Simulation;

/// <summary>
/// The player's persistent target. In these layouts the player sees by darkvision alone and the monsters have
/// none and stand more than 5 ft away, so they never notice the player and stay where they are.
/// </summary>
public class TargetingTests
{
    private static readonly CreatureSetup SeesInTheDark = Layouts.InTheDark with { DarkvisionFeet = 60 };
    private static readonly CreatureSetup Dummy = Fighters.As(Fighters.Dummy);
    private static readonly CreatureId Player = new(1);

    [Fact]
    public void With_no_target_selected_the_target_is_the_nearest_visible_hostile()
    {
        var run = Fighters.Create(1, Layouts.Parse(
            SeesInTheDark,
            Dummy,
            "##########",
            "#c.......#",
            "#........#",
            "#....@..c#",
            "##########"));

        // #2 is 4 tiles away, #3 is 3.
        Assert.Equal(new CreatureId(3), run.Snapshot().Player.Target);
        Assert.Equal(new CreatureId(3), run.Snapshot().Target!.Id);
    }

    [Fact]
    public void A_selected_target_stays_selected_even_when_another_hostile_is_nearer()
    {
        var run = Fighters.Create(1, Layouts.Parse(
            SeesInTheDark,
            Dummy,
            "##########",
            "#c.......#",
            "#........#",
            "#....@..c#",
            "##########"));

        run.Submit(new CycleTargetCommand(0, Player));
        run.Submit(new MoveCommand(1, Player, Direction.East));
        run.Submit(new StopCommand(12, Player));
        run.Advance(40);

        // The player walked up to #3, but #2 stays the target.
        Assert.Equal(new Position(7, 3), run.Snapshot().Player.Position);
        Assert.Equal(new CreatureId(2), run.Snapshot().Player.Target);
    }

    [Fact]
    public void A_target_that_leaves_sight_is_dropped()
    {
        var run = Fighters.Create(1, Layouts.Parse(
            SeesInTheDark,
            Dummy,
            "########################",
            "#c....@................#",
            "########################"));
        Assert.Equal(new CreatureId(2), run.Snapshot().Player.Target);

        // Darkvision reaches 60 ft (12 tiles); walk until the dummy is 13 tiles away.
        run.Submit(new MoveCommand(0, Player, Direction.East));
        run.Submit(new StopCommand(75, Player));
        run.Advance(80);

        Assert.Equal(14, run.Snapshot().Player.Position.X);
        Assert.Null(run.Snapshot().Player.Target);
    }

    [Fact]
    public void A_target_that_dies_is_replaced_by_the_nearest_remaining_visible_hostile()
    {
        var fragile = Fighters.Monster("fragile", armorClass: 1, hitPoints: 1, attack: null);
        var setup = Layouts.Parse(
            Layouts.WithTorch,
            Dummy,
            "#######",
            "#@c..c#",
            "#######");
        setup = setup with { Creatures = new ValueList<CreatureSetup>([setup.Creatures[0], setup.Creatures[1] with { Monster = fragile }, setup.Creatures[2]]) };
        var seed = Fighters.FirstSeed(s =>
        {
            var trial = Fighters.Create(s, setup);
            trial.Submit(new AttackCommand(0, Player));
            trial.Advance(1);
            return trial.EventsOf<CreatureDied>().Any();
        });
        var run = Fighters.Create(seed, setup);
        Assert.Equal(new CreatureId(2), run.Snapshot().Player.Target);

        run.Submit(new AttackCommand(0, Player));
        run.Advance(1);

        Assert.Equal(new CreatureDied(0, new CreatureId(2), Player), Assert.Single(run.EventsOf<CreatureDied>()));
        Assert.Equal(new CreatureId(3), run.Snapshot().Player.Target);
        Assert.DoesNotContain(run.Snapshot().VisibleCreatures, c => c.Id == new CreatureId(2));
    }

    [Fact]
    public void Cycling_moves_through_the_visible_hostiles_in_id_order_and_wraps_around()
    {
        var run = Fighters.Create(1, Layouts.Parse(
            SeesInTheDark,
            Dummy,
            "###########",
            "#c........#",
            "#....@..c.#",
            "#.........#",
            "#.c.......#",
            "###########"));

        // #2 is 4 tiles away, #3 is 3 and #4 is 3 (lowest id wins a tie).
        var targets = new List<int> { run.Snapshot().Player.Target!.Value.Value };
        for (var i = 0; i < 4; i++)
        {
            run.Submit(new CycleTargetCommand(i, Player));
            run.Advance(1);
            targets.Add(run.Snapshot().Player.Target!.Value.Value);
        }

        Assert.Equal([3, 4, 2, 3, 4], targets);
    }

    [Fact]
    public void Cycling_skips_hostiles_out_of_sight()
    {
        var run = Fighters.Create(1, Layouts.Parse(
            SeesInTheDark,
            Dummy,
            "##########",
            "#c...#..c#",
            "#....#...#",
            "#.@..#...#",
            "##########"));

        run.Submit(new CycleTargetCommand(0, Player));
        run.Submit(new CycleTargetCommand(1, Player));
        run.Advance(2);

        Assert.Equal(new CreatureId(2), run.Snapshot().Player.Target);
        Assert.DoesNotContain(run.Snapshot().VisibleCreatures, c => c.Id == new CreatureId(3));
    }

    [Fact]
    public void With_no_hostile_in_sight_there_is_no_target_and_cycling_changes_nothing()
    {
        var run = Fighters.Create(1, Layouts.Parse(
            SeesInTheDark,
            "#####",
            "#.@.#",
            "#####"));

        run.Submit(new CycleTargetCommand(0, Player));
        run.Advance(1);

        Assert.Null(run.Snapshot().Player.Target);
        Assert.Null(run.Snapshot().Target);
    }
}
