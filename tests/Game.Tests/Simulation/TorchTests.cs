using Game.Core;

namespace Game.Tests.Simulation;

public class TorchTests
{
    private const int OneHour = 36_000;

    [Fact]
    public void The_player_sets_out_with_a_lit_torch_and_no_darkvision()
    {
        var snapshot = Run.Create(5).Snapshot();

        Assert.Equal(OneHour, snapshot.Player.TorchTicksLeft);
        Assert.Equal(0, snapshot.Player.DarkvisionFeet);
        Assert.Equal(Light.Bright, snapshot.Sight[snapshot.Player.Position]);
        Assert.Equal(Light.Bright, snapshot.Sight[snapshot.Player.Position.Step(Direction.East)]);
    }

    [Fact]
    public void A_torch_burns_out_after_exactly_one_hour_and_its_light_goes_with_an_event()
    {
        var run = Run.Create(5);
        var player = run.Snapshot().Player.Position;

        run.Advance(OneHour - 1);
        Assert.Empty(run.Events.OfType<TorchBurnedOut>());
        Assert.Equal(1, run.Snapshot().Player.TorchTicksLeft);
        Assert.Equal(Light.Bright, run.Snapshot().Sight[player.Step(Direction.East)]);

        run.Advance(1);

        var snapshot = run.Snapshot();
        Assert.Equal([new TorchBurnedOut(OneHour - 1, run.PlayerId)], run.Events.OfType<TorchBurnedOut>());
        Assert.Equal(0, snapshot.Player.TorchTicksLeft);
        Assert.Equal(Light.Dark, snapshot.Sight[player]);
        Assert.Null(snapshot.Sight[player.Step(Direction.East)]);
    }

    [Fact]
    public void Paused_time_does_not_burn_the_torch()
    {
        var run = Run.Create(5);
        run.Submit(new TogglePauseCommand(Tick: 100));
        run.Submit(new TogglePauseCommand(Tick: 600));

        run.Advance(OneHour + 500);

        Assert.Equal([new TorchBurnedOut(OneHour + 500 - 1, run.PlayerId)], run.Events.OfType<TorchBurnedOut>());
    }

    [Fact]
    public void A_burnt_out_torch_stays_out()
    {
        var run = Run.Create(5);

        run.Advance(2 * OneHour);

        Assert.Single(run.Events.OfType<TorchBurnedOut>());
        Assert.Equal(0, run.Snapshot().Player.TorchTicksLeft);
    }
}
