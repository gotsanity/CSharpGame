using Game.Core;

namespace Game.Tests.Simulation;

public class EventTests
{
    [Fact]
    public void Events_cannot_be_modified_through_the_seam()
    {
        var run = Run.Create(1);
        run.Submit(new TogglePauseCommand(0));
        run.Advance(1);

        var events = Assert.IsAssignableFrom<ICollection<GameEvent>>(run.Events);
        Assert.True(events.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => events.Clear());
    }

    [Fact]
    public void A_front_end_can_read_only_the_events_since_its_last_read()
    {
        var run = Run.Create(1);
        run.Submit(new TogglePauseCommand(2));
        run.Submit(new TogglePauseCommand(4));
        run.Submit(new TogglePauseCommand(6));

        run.Advance(5);
        var first = run.EventsSince(0);
        run.Advance(5);
        var second = run.EventsSince(first.Count);

        Assert.Equal([new WorldPaused(2), new WorldResumed(4)], first);
        Assert.Equal([new WorldPaused(6)], second);
        Assert.Empty(run.EventsSince(run.Events.Count));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void Reading_events_from_outside_the_history_is_rejected(int cursor)
    {
        var run = Run.Create(1);

        Assert.Throws<ArgumentOutOfRangeException>(() => run.EventsSince(cursor));
    }
}
