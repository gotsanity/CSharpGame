using Game.Tui.Input;

namespace Game.Tests.Input;

/// <summary>Choosing the movement mode at startup while the terminal's keyboard capabilities are still arriving.</summary>
public class MovementModeProbeTests
{
    [Fact]
    public void Waits_while_the_capabilities_are_unknown()
    {
        Assert.Null(MovementModeProbe.Decide(reportsKeyReleases: null, waited: TimeSpan.Zero));
        Assert.Null(MovementModeProbe.Decide(reportsKeyReleases: null, waited: MovementModeProbe.Patience - TimeSpan.FromMilliseconds(1)));
    }

    [Fact]
    public void Falls_back_once_patience_runs_out()
    {
        Assert.Equal(false, MovementModeProbe.Decide(reportsKeyReleases: null, waited: MovementModeProbe.Patience));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Decides_as_soon_as_the_capabilities_are_known(bool reportsKeyReleases)
    {
        Assert.Equal(reportsKeyReleases, MovementModeProbe.Decide(reportsKeyReleases, waited: TimeSpan.Zero));
        Assert.Equal(reportsKeyReleases, MovementModeProbe.Decide(reportsKeyReleases, waited: TimeSpan.FromSeconds(5)));
    }
}
