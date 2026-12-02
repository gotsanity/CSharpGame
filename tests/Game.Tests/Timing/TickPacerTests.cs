using Game.Tui.Timing;

namespace Game.Tests.Timing;

public class TickPacerTests
{
    [Fact]
    public void Each_frame_advances_the_run_to_the_real_time_that_has_elapsed()
    {
        var pacer = new TickPacer();

        Assert.Equal(new FramePlan(TicksToAdvance: 3, Stalled: false), pacer.Plan(realTicksElapsed: 3, runTick: 0));
        Assert.Equal(new FramePlan(TicksToAdvance: 2, Stalled: false), pacer.Plan(realTicksElapsed: 5, runTick: 3));
        Assert.Equal(new FramePlan(TicksToAdvance: 0, Stalled: false), pacer.Plan(realTicksElapsed: 5, runTick: 5));
    }

    [Fact]
    public void Up_to_one_second_behind_is_caught_up()
    {
        var pacer = new TickPacer();

        Assert.Equal(new FramePlan(TicksToAdvance: 10, Stalled: false), pacer.Plan(realTicksElapsed: 10, runTick: 0));
    }

    [Fact]
    public void More_than_one_second_behind_drops_the_backlog_and_reports_a_stall()
    {
        var pacer = new TickPacer();

        Assert.Equal(new FramePlan(TicksToAdvance: 0, Stalled: true), pacer.Plan(realTicksElapsed: 37, runTick: 0));
    }

    [Fact]
    public void After_a_stall_time_is_counted_from_where_the_run_was_left()
    {
        var pacer = new TickPacer();
        pacer.Plan(realTicksElapsed: 137, runTick: 100);

        Assert.Equal(new FramePlan(TicksToAdvance: 2, Stalled: false), pacer.Plan(realTicksElapsed: 139, runTick: 100));
        Assert.Equal(new FramePlan(TicksToAdvance: 1, Stalled: false), pacer.Plan(realTicksElapsed: 140, runTick: 102));
    }

    [Fact]
    public void A_run_ahead_of_real_time_waits()
    {
        var pacer = new TickPacer();

        Assert.Equal(new FramePlan(TicksToAdvance: 0, Stalled: false), pacer.Plan(realTicksElapsed: 4, runTick: 6));
    }
}
