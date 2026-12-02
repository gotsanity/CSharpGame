using Game.Core;

namespace Game.Tui;

/// <summary>The line of prose shown for an event, if it is worth telling the player about. A stand-in for the full combat log.</summary>
public static class MessageText
{
    public static string? For(GameEvent gameEvent) => gameEvent switch
    {
        CreatureDescended descended => $"You descend to floor {descended.Floor} of {Floors.Count}.",
        NoStairsHere => "There are no stairs down here.",
        _ => null,
    };
}
