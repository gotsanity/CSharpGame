using Game.Core;

namespace Game.Tests.Simulation;

public class MovementTests
{
    public static TheoryData<Direction> AllDirections() => new(Enum.GetValues<Direction>());

    [Theory]
    [MemberData(nameof(AllDirections))]
    public void A_30_ft_creature_holding_a_move_advances_one_tile_every_10_ticks(Direction direction)
    {
        var seed = Seeds.WithRoomToWalk(direction, tiles: 6);
        var run = Run.Create(seed);
        var start = run.Snapshot().Player.Position;
        Assert.Equal(30, run.Snapshot().Player.SpeedFeet);

        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, direction));
        run.Advance(60);

        var steps = run.Events.OfType<CreatureMoved>().ToList();
        Assert.Equal([0L, 10L, 20L, 30L, 40L, 50L], steps.Select(e => e.Tick));
        var (dx, dy) = direction.Offset();
        Assert.Equal(new Position(start.X + 6 * dx, start.Y + 6 * dy), run.Snapshot().Player.Position);
    }

    [Fact]
    public void A_diagonal_step_costs_the_same_5_ft_as_an_orthogonal_one()
    {
        var orthogonal = TilesWalkedIn(Direction.East, ticks: 120);
        var diagonal = TilesWalkedIn(Direction.SouthEast, ticks: 120);

        Assert.Equal(12, orthogonal);
        Assert.Equal(orthogonal, diagonal);
    }

    [Fact]
    public void A_move_from_rest_steps_on_its_very_first_tick()
    {
        var run = Run.Create(Seeds.WithRoomToWalk(Direction.North, tiles: 1));
        var start = run.Snapshot().Player.Position;
        run.Submit(new MoveCommand(Tick: 30, run.PlayerId, Direction.North));

        run.Advance(31);

        Assert.Equal([new CreatureMoved(30, run.PlayerId, start, start.Step(Direction.North))], run.Events.OfType<CreatureMoved>());
    }

    [Fact]
    public void Stopping_and_moving_again_does_not_skip_the_wait_for_the_next_step()
    {
        var run = Run.Create(Seeds.WithRoomToWalk(Direction.North, tiles: 3));
        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, Direction.North));
        run.Submit(new StopCommand(Tick: 1, run.PlayerId));
        run.Submit(new MoveCommand(Tick: 2, run.PlayerId, Direction.North));

        run.Advance(30);

        // Re-pressing cannot beat the creature's speed: the second step still waits for tick 10.
        Assert.Equal([0L, 10L, 20L], run.Events.OfType<CreatureMoved>().Select(e => e.Tick));
    }

    [Fact]
    public void The_snapshot_shows_the_heading_and_progress_toward_the_next_step()
    {
        var run = Run.Create(Seeds.WithRoomToWalk(Direction.East, tiles: 2));
        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, Direction.East));

        // Tick 0 spends the banked step; ticks 1-4 each earn 30 of the 300 foot-ticks a 5-ft step costs.
        run.Advance(5);

        var player = run.Snapshot().Player;
        Assert.Equal(Direction.East, player.Heading);
        Assert.Equal(120, player.MovementBudget);
        Assert.Equal(300, CreatureSnapshot.StepCost);
    }

    [Fact]
    public void A_held_move_keeps_going_with_no_further_commands()
    {
        var seed = Seeds.WithRoomToWalk(Direction.East, tiles: 4);
        var run = Run.Create(seed);
        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, Direction.East));
        run.Advance(1);
        var afterFirstStep = run.Snapshot().Player.Position;

        run.Advance(30);

        Assert.Equal(afterFirstStep with { X = afterFirstStep.X + 3 }, run.Snapshot().Player.Position);
    }

    [Fact]
    public void Stop_ends_a_held_move()
    {
        var seed = Seeds.WithRoomToWalk(Direction.South, tiles: 6);
        var run = Run.Create(seed);
        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, Direction.South));
        run.Submit(new StopCommand(Tick: 15, run.PlayerId));

        run.Advance(60);

        Assert.Equal(2, run.Events.OfType<CreatureMoved>().Count());
    }

    [Fact]
    public void A_move_stamped_for_a_later_tick_waits_for_that_tick()
    {
        var seed = Seeds.WithRoomToWalk(Direction.West, tiles: 1);
        var run = Run.Create(seed);
        run.Submit(new MoveCommand(Tick: 25, run.PlayerId, Direction.West));

        run.Advance(40);

        Assert.Equal(25, run.Events.OfType<CreatureMoved>().First().Tick);
    }

    private static int TilesWalkedIn(Direction direction, int ticks)
    {
        var run = Run.Create(Seeds.WithRoomToWalk(direction, tiles: ticks / 10));
        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, direction));
        run.Advance(ticks);
        return run.Events.OfType<CreatureMoved>().Count();
    }
}
