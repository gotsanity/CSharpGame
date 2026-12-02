using Game.Core;

namespace Game.Tests.Simulation;

public class ExploredMapTests
{
    // A 3-wide hall, 27 floor tiles long, with an unlit creature near the west end.
    private static readonly string[] Hall =
    [
        "#############################",
        "#...c.......................#",
        "#@..........................#",
        "#...........................#",
        "#############################",
    ];

    [Fact]
    public void At_the_start_the_explored_map_is_what_the_player_can_see()
    {
        var run = Run.Create(1, Layouts.Parse(Layouts.WithTorch, Hall));

        var snapshot = run.Snapshot();

        Assert.Equal(
            [
                "##########",
                "#.........",
                "#.........",
                "#.........",
                "##########",
            ],
            Layouts.DrawExplored(snapshot));
    }

    [Fact]
    public void Tiles_once_seen_stay_explored_after_leaving_sight()
    {
        var run = Run.Create(1, Layouts.Parse(Layouts.WithTorch, Hall));
        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, Direction.East));
        run.Submit(new StopCommand(Tick: 150, run.PlayerId));

        run.Advance(200);

        // Fifteen steps east to (16, 2): the torch now lights x 8-24, and the west end is out of sight.
        var snapshot = run.Snapshot();
        Assert.Equal(new Position(16, 2), snapshot.Player.Position);
        Assert.False(snapshot.Sight.CanSee(new Position(1, 2)));
        Assert.Equal(
            [
                "#########################",
                "#........................",
                "#........................",
                "#........................",
                "#########################",
            ],
            Layouts.DrawExplored(snapshot));
    }

    [Fact]
    public void A_creature_in_sight_is_visible_and_one_out_of_sight_is_not()
    {
        var run = Run.Create(1, Layouts.Parse(Layouts.WithTorch, Hall));
        var other = new CreatureId(2);
        Assert.Equal([other], run.Snapshot().VisibleCreatures.Select(c => c.Id));

        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, Direction.East));
        run.Submit(new StopCommand(Tick: 150, run.PlayerId));
        run.Advance(200);

        // The creature at (4, 1) is now 12 tiles behind the torch's reach, in the dark.
        var snapshot = run.Snapshot();
        Assert.True(snapshot.Explored[new Position(4, 1)]);
        Assert.Empty(snapshot.VisibleCreatures);
    }

    [Fact]
    public void A_creature_carrying_its_own_light_is_visible_from_beyond_the_players_light()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.InTheDark,
            Layouts.WithTorch,
            "#####################",
            "#@.................c#",
            "#####################"));

        var snapshot = run.Snapshot();

        Assert.Equal([new CreatureId(2)], snapshot.VisibleCreatures.Select(c => c.Id));
        Assert.Null(snapshot.Sight[new Position(10, 1)]);
        Assert.True(snapshot.Explored[new Position(19, 1)]);
        Assert.False(snapshot.Explored[new Position(10, 1)]);
    }

    [Fact]
    public void A_replay_of_a_hand_built_run_reproduces_its_sight_and_explored_map()
    {
        var run = Run.Create(1, Layouts.Parse(Layouts.WithTorch, Hall));
        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, Direction.East));
        run.Submit(new StopCommand(Tick: 150, run.PlayerId));
        run.Advance(200);

        var replayed = Run.Replay(run.Record());

        Assert.Equal(run.Snapshot(), replayed.Snapshot());
        Assert.Equal(run.Events, replayed.Events);
    }
}
