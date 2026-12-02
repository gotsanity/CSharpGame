using Game.Core;

namespace Game.Tui;

/// <summary>The line of prose for a non-combat event worth telling the player about; the combat log (<see cref="Prose.CombatProse"/>) shows it.</summary>
public static class MessageText
{
    /// <summary>
    /// The line for <paramref name="gameEvent"/>, told from the player's side: "you" for the player, and another
    /// creature by name from <paramref name="snapshot"/> ("something" once it is gone). Null if not worth telling.
    /// </summary>
    public static string? For(GameEvent gameEvent, RunSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(gameEvent);
        ArgumentNullException.ThrowIfNull(snapshot);
        return gameEvent switch
        {
            CreatureDescended descended => $"You descend to floor {descended.Floor} of {Floors.Count}.",
            NoStairsHere => "There are no stairs down here.",
            DoorOpened e => ByPlayer(e.Creature) ? "You open the door." : $"{Name(e.Creature)} opens a door.",
            DoorClosed e => ByPlayer(e.Creature) ? "You close the door." : $"{Name(e.Creature)} closes a door.",
            DoorUnlocked e => ByPlayer(e.Creature) ? "You unlock the door with its key and open it." : $"{Name(e.Creature)} unlocks a door and opens it.",
            DoorIsLocked e => ByPlayer(e.Creature) ? "The door is locked." : $"{Name(e.Creature)} tries a locked door.",
            KeyPickedUp e => ByPlayer(e.Creature) ? "You pick up a key." : $"{Name(e.Creature)} picks up a key.",
            DoorwayBlocked e when ByPlayer(e.Creature) => "Something is in the doorway.",
            NoDoorToOpenOrClose e when ByPlayer(e.Creature) => "There is no door here to open or close.",
            SeveralDoorsHere e when ByPlayer(e.Creature) => "There are two doors here — step toward the one you mean.",
            _ => null,
        };

        bool ByPlayer(CreatureId creature) => creature == snapshot.PlayerId;

        string Name(CreatureId creature) =>
            snapshot.Creatures.FirstOrDefault(c => c.Id == creature) is { Name: { } name } ? $"The {name.ToLowerInvariant()}" : "Something";
    }
}
