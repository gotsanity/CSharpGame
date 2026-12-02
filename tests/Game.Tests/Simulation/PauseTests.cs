using Game.Core;

namespace Game.Tests.Simulation;

public class PauseTests
{
    [Fact]
    public void While_paused_advancing_the_clock_changes_no_world_state()
    {
        var run = Run.Create(Seeds.WithRoomToWalk(Direction.East, tiles: 6));
        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, Direction.East));
        run.Submit(new TogglePauseCommand(Tick: 15));
        run.Advance(16);
        var atPause = run.Snapshot();
        var eventsAtPause = run.Events.Count;

        run.Advance(200);

        var later = run.Snapshot();
        Assert.True(later.Paused);
        Assert.Equal(216, later.Tick);
        // The whole snapshot, creature heading and movement progress included, is unchanged apart from the clock.
        Assert.Equal(Direction.East, later.Player.Heading);
        Assert.Equal(atPause with { Tick = later.Tick }, later);
        Assert.Equal(eventsAtPause, run.Events.Count);
    }

    [Fact]
    public void Unpausing_resumes_the_world_where_it_left_off()
    {
        var run = Run.Create(Seeds.WithRoomToWalk(Direction.East, tiles: 6));
        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, Direction.East));
        run.Submit(new TogglePauseCommand(Tick: 15));
        run.Submit(new TogglePauseCommand(Tick: 100));

        run.Advance(130);

        var snapshot = run.Snapshot();
        Assert.False(snapshot.Paused);
        Assert.Equal(130 - 85, snapshot.WorldTick);
        // Steps at ticks 0 and 10; ticks 11-14 bank 4 of the 10 world ticks the next step needs; ticks 15-99
        // are frozen; the held move carries on and the remaining 6 world ticks run 100-105.
        Assert.Equal(
            [0L, 10L, 105L, 115L, 125L],
            run.Events.OfType<CreatureMoved>().Select(e => e.Tick));
    }

    [Fact]
    public void A_move_submitted_while_paused_is_held_and_steps_as_soon_as_the_world_resumes()
    {
        var run = Run.Create(Seeds.WithRoomToWalk(Direction.South, tiles: 2));
        var start = run.Snapshot().Player.Position;
        run.Submit(new TogglePauseCommand(Tick: 0));
        run.Submit(new MoveCommand(Tick: 20, run.PlayerId, Direction.South));
        run.Advance(50);

        var whilePaused = run.Snapshot();
        Assert.Equal(start, whilePaused.Player.Position);
        Assert.Equal(Direction.South, whilePaused.Player.Heading);
        Assert.Empty(run.Events.OfType<CreatureMoved>());

        run.Submit(new TogglePauseCommand(Tick: 50));
        run.Advance(1);

        Assert.Equal([new CreatureMoved(50, run.PlayerId, start, start.Step(Direction.South))], run.Events.OfType<CreatureMoved>());
    }

    [Fact]
    public void A_pause_command_pauses_a_running_world_and_leaves_a_paused_one_paused()
    {
        var run = Run.Create(1);
        run.Submit(new PauseCommand(Tick: 2));
        run.Submit(new PauseCommand(Tick: 5));

        run.Advance(10);

        Assert.True(run.Snapshot().Paused);
        Assert.Equal(2, run.Snapshot().WorldTick);
        Assert.Equal([new WorldPaused(2)], run.Events.Where(e => e is WorldPaused or WorldResumed));
    }

    [Fact]
    public void Pausing_and_unpausing_are_reported_as_events()
    {
        var run = Run.Create(1);
        run.Submit(new TogglePauseCommand(Tick: 3));
        run.Submit(new TogglePauseCommand(Tick: 8));

        run.Advance(10);

        Assert.Equal(
            [new WorldPaused(3), new WorldResumed(8)],
            run.Events.Where(e => e is WorldPaused or WorldResumed));
    }
}
