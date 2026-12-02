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
    public void Doors_and_keys_are_told_to_the_player()
    {
        var at = new Position(4, 5);
        Assert.Equal("You open the door.", MessageText.For(new DoorOpened(3, Player, at)));
        Assert.Equal("You close the door.", MessageText.For(new DoorClosed(3, Player, at)));
        Assert.Equal("You unlock the door with its key and open it.", MessageText.For(new DoorUnlocked(3, Player, at)));
        Assert.Equal("The door is locked.", MessageText.For(new DoorIsLocked(3, Player, at)));
        Assert.Equal("Something is in the doorway.", MessageText.For(new DoorwayBlocked(3, Player, at)));
        Assert.Equal("There is no door here to open or close.", MessageText.For(new NoDoorToOpenOrClose(3, Player, null)));
        Assert.Equal("You pick up a key.", MessageText.For(new KeyPickedUp(3, Player, at, new Position(9, 9))));
    }

    [Fact]
    public void Routine_events_are_not_logged()
    {
        Assert.Null(MessageText.For(new CreatureMoved(3, Player, new Position(1, 1), new Position(2, 1))));
        Assert.Null(MessageText.For(new WorldPaused(3)));
    }
}
