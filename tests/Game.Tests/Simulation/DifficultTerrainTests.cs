using Game.Core;

namespace Game.Tests.Simulation;

/// <summary>Rubble (<c>:</c>) is difficult terrain: each 5 ft moved into it costs 10 ft (SRD 5.2.1).</summary>
public class DifficultTerrainTests
{
    [Fact]
    public void A_30_ft_creature_crossing_difficult_terrain_moves_one_tile_every_20_ticks_instead_of_10()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.InTheDark,
            "#######",
            "#@::::#",
            "#######"));

        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, Direction.East));
        run.Advance(100);

        Assert.Equal([0L, 20L, 40L, 60L], run.Events.OfType<CreatureMoved>().Select(e => e.Tick));
        Assert.Equal(new Position(5, 1), run.Snapshot().Player.Position);
    }

    [Fact]
    public void Only_the_steps_into_difficult_terrain_cost_double()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.InTheDark,
            "##########",
            "#@..::..##",
            "##########"));

        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, Direction.East));
        run.Advance(100);

        // Floor, floor, rubble (paid off by tick 40), rubble (paid off by 60), then floor at the usual pace.
        Assert.Equal([0L, 10L, 20L, 40L, 60L, 70L], run.Events.OfType<CreatureMoved>().Select(e => e.Tick));
    }

    [Fact]
    public void A_diagonal_step_into_difficult_terrain_costs_double_too()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.InTheDark,
            "######",
            "#@...#",
            "#.:..#",
            "#..:.#",
            "######"));

        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, Direction.SouthEast));
        run.Advance(60);

        Assert.Equal([0L, 20L], run.Events.OfType<CreatureMoved>().Select(e => e.Tick));
    }

    [Fact]
    public void Stopping_on_difficult_terrain_does_not_skip_paying_for_it()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.InTheDark,
            "#######",
            "#@:...#",
            "#######"));

        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, Direction.East));
        run.Submit(new StopCommand(Tick: 1, run.PlayerId));
        run.Submit(new MoveCommand(Tick: 5, run.PlayerId, Direction.East));
        run.Advance(40);

        Assert.Equal([0L, 20L, 30L], run.Events.OfType<CreatureMoved>().Select(e => e.Tick));
    }

    [Fact]
    public void Rubble_does_not_block_sight()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.WithTorch,
            "########",
            "#@:::..#",
            "########"));

        // Bright light reaches 4 tiles and dim light beyond, straight across the rubble to the far wall.
        Assert.Equal(
            [
                "BBBBBBDD",
                "BBBBBBDD",
                "BBBBBBDD",
            ],
            Layouts.DrawSight(run.Snapshot()));
        Assert.Equal(["########", "#.:::..#", "########"], Layouts.DrawExplored(run.Snapshot()));
    }

    [Fact]
    public void A_run_across_difficult_terrain_replays_exactly()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.InTheDark,
            "#######",
            "#@:.:.#",
            "#######"));
        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, Direction.East));
        run.Advance(80);

        var replay = Run.Replay(run.Record());

        Assert.Equal(run.Snapshot(), replay.Snapshot());
        Assert.Equal(run.Events, replay.Events);
    }
}
