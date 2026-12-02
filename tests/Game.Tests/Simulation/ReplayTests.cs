using Game.Core;

namespace Game.Tests.Simulation;

public class ReplayTests
{
    private const ulong Seed = 2026;

    [Fact]
    public void The_same_seed_and_input_log_produce_the_same_events_and_final_snapshot()
    {
        // Played live: commands arrive a few at a time between uneven Advance calls, as a front end sends them.
        var live = Run.Create(Seed);
        live.Submit(new MoveCommand(0, live.PlayerId, Direction.East));
        live.Advance(7);
        live.Submit(new MoveCommand(7, live.PlayerId, Direction.SouthEast));
        live.Advance(23);
        live.Submit(new TogglePauseCommand(30));
        live.Submit(new MoveCommand(41, live.PlayerId, Direction.North));
        live.Advance(33);
        live.Submit(new TogglePauseCommand(63));
        live.Submit(new MoveCommand(63, live.PlayerId, Direction.West));
        live.Submit(new StopCommand(90, live.PlayerId));
        live.Advance(400);

        // Replayed: the recorded log is submitted up front and the clock is run in one go.
        var replay = Run.Create(Seed);
        foreach (var command in live.InputLog)
        {
            replay.Submit(command);
        }

        replay.Advance(463);

        Assert.NotEmpty(live.Events.OfType<CreatureMoved>());
        Assert.Equal(live.Events, replay.Events);
        Assert.Equal(live.Snapshot(), replay.Snapshot());
    }

    [Fact]
    public void The_input_log_holds_applied_commands_in_the_order_they_applied()
    {
        var run = Run.Create(Seed);
        run.Submit(new StopCommand(5, run.PlayerId));
        run.Submit(new MoveCommand(2, run.PlayerId, Direction.South));
        run.Submit(new TogglePauseCommand(5));
        run.Submit(new MoveCommand(50, run.PlayerId, Direction.North));

        run.Advance(10);

        Assert.Equal(
            [new MoveCommand(2, run.PlayerId, Direction.South), new StopCommand(5, run.PlayerId), new TogglePauseCommand(5)],
            run.InputLog);
    }
}
