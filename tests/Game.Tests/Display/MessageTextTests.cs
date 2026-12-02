using Game.Content;
using Game.Core;
using Game.Tui;

namespace Game.Tests.Display;

public class MessageTextTests
{
    // A run with the player (creature 1) and one named monster (creature 2).
    private static readonly RunSnapshot Snapshot = Run.Create(1, setup: null, StarterContent.Load().Content!).Snapshot();
    private static readonly CreatureId Player = Snapshot.PlayerId;
    private static readonly CreatureSnapshot Monster = Snapshot.Creatures.Single(c => c.Id != Snapshot.PlayerId);

    [Fact]
    public void Taking_the_stairs_and_missing_them_are_both_told_to_the_player()
    {
        Assert.Equal("You descend to floor 2 of 10.", MessageText.For(new CreatureDescended(3, Player, 2, new Position(4, 5)), Snapshot));
        Assert.Equal("There are no stairs down here.", MessageText.For(new NoStairsHere(3, Player, new Position(4, 5)), Snapshot));
    }

    [Fact]
    public void Doors_and_keys_are_told_to_the_player()
    {
        var at = new Position(4, 5);
        Assert.Equal("You open the door.", MessageText.For(new DoorOpened(3, Player, at), Snapshot));
        Assert.Equal("You close the door.", MessageText.For(new DoorClosed(3, Player, at), Snapshot));
        Assert.Equal("You unlock the door with its key and open it.", MessageText.For(new DoorUnlocked(3, Player, at), Snapshot));
        Assert.Equal("The door is locked.", MessageText.For(new DoorIsLocked(3, Player, at), Snapshot));
        Assert.Equal("Something is in the doorway.", MessageText.For(new DoorwayBlocked(3, Player, at), Snapshot));
        Assert.Equal("There is no door here to open or close.", MessageText.For(new NoDoorToOpenOrClose(3, Player, null), Snapshot));
        Assert.Equal(
            "There are two doors here — step toward the one you mean.", MessageText.For(new SeveralDoorsHere(3, Player), Snapshot));
        Assert.Equal("You pick up a key.", MessageText.For(new KeyPickedUp(3, Player, at, new Position(9, 9)), Snapshot));
    }

    [Fact]
    public void A_door_another_creature_works_names_that_creature()
    {
        var at = new Position(4, 5);
        var the = $"The {Monster.Name!.ToLowerInvariant()}";
        Assert.Equal($"{the} opens a door.", MessageText.For(new DoorOpened(3, Monster.Id, at), Snapshot));
        Assert.Equal($"{the} closes a door.", MessageText.For(new DoorClosed(3, Monster.Id, at), Snapshot));
        Assert.Equal($"{the} unlocks a door and opens it.", MessageText.For(new DoorUnlocked(3, Monster.Id, at), Snapshot));
        Assert.Equal($"{the} tries a locked door.", MessageText.For(new DoorIsLocked(3, Monster.Id, at), Snapshot));
        Assert.Equal($"{the} picks up a key.", MessageText.For(new KeyPickedUp(3, Monster.Id, at, new Position(9, 9)), Snapshot));

        // A creature no longer here is something unseen.
        Assert.Equal("Something opens a door.", MessageText.For(new DoorOpened(3, new CreatureId(99), at), Snapshot));

        // Fumbling for a door that is not there is only worth telling about the player.
        Assert.Null(MessageText.For(new NoDoorToOpenOrClose(3, Monster.Id, null), Snapshot));
        Assert.Null(MessageText.For(new DoorwayBlocked(3, Monster.Id, at), Snapshot));
    }

    [Fact]
    public void Routine_events_are_not_logged()
    {
        Assert.Null(MessageText.For(new CreatureMoved(3, Player, new Position(1, 1), new Position(2, 1)), Snapshot));
        Assert.Null(MessageText.For(new WorldPaused(3), Snapshot));
    }
}
