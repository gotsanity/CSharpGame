using Game.Core;

namespace Game.Tui;

/// <summary>The line of prose for a non-combat event worth telling the player about; the combat log (<see cref="Prose.CombatProse"/>) shows it.</summary>
public static class MessageText
{
    public static string? For(GameEvent gameEvent) => gameEvent switch
    {
        CreatureDescended descended => $"You descend to floor {descended.Floor} of {Floors.Count}.",
        NoStairsHere => "There are no stairs down here.",
        DoorOpened => "You open the door.",
        DoorClosed => "You close the door.",
        DoorUnlocked => "You unlock the door with its key and open it.",
        DoorIsLocked => "The door is locked.",
        DoorwayBlocked => "Something is in the doorway.",
        NoDoorToOpenOrClose => "There is no door here to open or close.",
        KeyPickedUp => "You pick up a key.",
        _ => null,
    };
}
