using Game.Core;

namespace Game.Tests.Simulation;

public class ClockTests
{
    private const ulong Seed = 12345;

    [Fact]
    public void A_new_run_starts_at_tick_zero_with_its_seed()
    {
        var run = Run.Create(Seed);

        var snapshot = run.Snapshot();

        Assert.Equal(Seed, snapshot.Seed);
        Assert.Equal(0, snapshot.Tick);
        Assert.Equal(0, snapshot.WorldTick);
        Assert.False(snapshot.Paused);
    }

    [Fact]
    public void The_world_advances_with_no_commands_submitted()
    {
        var run = Run.Create(Seed);

        run.Advance(25);
        run.Advance(10);

        var snapshot = run.Snapshot();
        Assert.Equal(35, snapshot.Tick);
        Assert.Equal(35, snapshot.WorldTick);
    }
}
