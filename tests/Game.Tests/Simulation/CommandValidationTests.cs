using Game.Core;

namespace Game.Tests.Simulation;

public class CommandValidationTests
{
    [Fact]
    public void A_command_stamped_for_a_tick_already_processed_is_rejected()
    {
        var run = Run.Create(1);
        run.Advance(10);

        Assert.Throws<ArgumentOutOfRangeException>(() => run.Submit(new MoveCommand(Tick: 9, run.PlayerId, Direction.North)));
    }

    [Fact]
    public void A_command_for_a_creature_that_does_not_exist_is_rejected_when_submitted()
    {
        var run = Run.Create(1);

        Assert.Throws<ArgumentException>(() => run.Submit(new MoveCommand(Tick: 0, new CreatureId(999), Direction.North)));
        Assert.Throws<ArgumentException>(() => run.Submit(new StopCommand(Tick: 0, new CreatureId(999))));
    }

    [Fact]
    public void A_move_in_an_undefined_direction_is_rejected_when_submitted()
    {
        var run = Run.Create(1);

        Assert.Throws<ArgumentOutOfRangeException>(() => run.Submit(new MoveCommand(Tick: 0, run.PlayerId, (Direction)99)));
    }

    [Fact]
    public void A_rejected_command_leaves_the_run_untouched()
    {
        var run = Run.Create(Seeds.WithRoomToWalk(Direction.East, tiles: 1));
        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, Direction.East));
        Assert.ThrowsAny<ArgumentException>(() => run.Submit(new MoveCommand(Tick: 0, new CreatureId(999), Direction.East)));
        Assert.ThrowsAny<ArgumentException>(() => run.Submit(new MoveCommand(Tick: 0, run.PlayerId, (Direction)99)));

        // The tick still processes cleanly: the valid move applies and nothing of the rejected ones does.
        run.Advance(1);

        Assert.Equal([new MoveCommand(0, run.PlayerId, Direction.East)], run.Record().Commands);
        Assert.Single(run.Events.OfType<CreatureMoved>());
    }
}
