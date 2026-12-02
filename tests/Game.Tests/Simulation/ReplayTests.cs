using Game.Core;

namespace Game.Tests.Simulation;

public class ReplayTests
{
    private const ulong Seed = 2026;

    [Fact]
    public void The_same_seed_and_input_log_produce_the_same_events_and_final_snapshot()
    {
        var live = PlayLive();

        var replay = Run.Create(Seed);
        foreach (var command in live.Record().Commands)
        {
            replay.Submit(command);
        }

        replay.Advance(463);

        Assert.NotEmpty(live.Events.OfType<CreatureMoved>());
        Assert.Equal(live.Events, replay.Events);
        Assert.Equal(live.Snapshot(), replay.Snapshot());
    }

    [Fact]
    public void A_run_record_alone_replays_the_run_to_the_same_final_snapshot()
    {
        var live = PlayLive();
        var record = live.Record();

        var replay = Run.Replay(record);

        Assert.Equal(live.Snapshot(), replay.Snapshot());
        Assert.Equal(live.Events, replay.Events);
    }

    [Fact]
    public void A_record_written_out_by_hand_as_in_a_bug_report_replays()
    {
        // Seed, tick-stamped commands and the final tick are all a bug report needs (user story 100).
        // The seed is pinned to the floor generator's output: seed 0 starts the player with at least three tiles
        // of floor to the east. A change to the generator can move that start; if so, pick a new seed with
        // Seeds.WithRoomToWalk(Direction.East, tiles: 3) and write it in here.
        var player = new CreatureId(1);
        var record = new RunRecord(
            Seed: 0,
            Commands: new ValueList<Command>([new MoveCommand(0, player, Direction.East), new StopCommand(25, player)]),
            FinalTick: 40);

        var replay = Run.Replay(record);

        var snapshot = replay.Snapshot();
        Assert.Equal(40, snapshot.Tick);
        Assert.Equal(3, replay.Events.OfType<CreatureMoved>().Count());
        Assert.Equal(record, replay.Record());
    }

    [Fact]
    public void The_record_holds_the_seed_the_applied_commands_in_order_and_the_final_tick()
    {
        var run = Run.Create(Seed);
        run.Submit(new StopCommand(5, run.PlayerId));
        run.Submit(new MoveCommand(2, run.PlayerId, Direction.South));
        run.Submit(new TogglePauseCommand(5));
        run.Submit(new MoveCommand(50, run.PlayerId, Direction.North));

        run.Advance(10);

        var record = run.Record();
        Assert.Equal(Seed, record.Seed);
        Assert.Equal(10, record.FinalTick);
        Assert.Equal(
            [new MoveCommand(2, run.PlayerId, Direction.South), new StopCommand(5, run.PlayerId), new TogglePauseCommand(5)],
            record.Commands);
    }

    [Fact]
    public void A_record_with_a_command_after_its_final_tick_is_rejected()
    {
        var record = new RunRecord(1, new ValueList<Command>([new TogglePauseCommand(11)]), FinalTick: 10);

        Assert.Throws<ArgumentException>(() => Run.Replay(record));
    }

    /// <summary>Commands arrive a few at a time between uneven Advance calls, as a front end sends them.</summary>
    private static Run PlayLive()
    {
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
        return live;
    }
}
