using Game.Core;
using Game.Tui;

namespace Game.Tests.Display;

public class MessageTextTests
{
    private static readonly CreatureId Player = new(1);

    [Fact]
    public void Taking_the_stairs_and_missing_them_are_both_told_to_the_player()
    {
        Assert.Equal("You descend to floor 2 of 10.", MessageText.For(new CreatureDescended(3, Player, 2, new Position(4, 5))));
        Assert.Equal("There are no stairs down here.", MessageText.For(new NoStairsHere(3, Player, new Position(4, 5))));
    }

    [Fact]
    public void Routine_events_are_not_logged()
    {
        Assert.Null(MessageText.For(new CreatureMoved(3, Player, new Position(1, 1), new Position(2, 1))));
        Assert.Null(MessageText.For(new WorldPaused(3)));
    }
}
