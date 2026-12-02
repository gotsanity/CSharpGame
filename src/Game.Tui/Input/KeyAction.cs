using Game.Core;

namespace Game.Tui.Input;

/// <summary>Everything a key can be bound to. Each action has exactly one key.</summary>
public enum KeyAction
{
    MoveNorth,
    MoveNorthEast,
    MoveEast,
    MoveSouthEast,
    MoveSouth,
    MoveSouthWest,
    MoveWest,
    MoveNorthWest,
    Pause,
    Inventory,
    Cast,
    PickUp,
    OpenClose,
    Hide,
    Search,
    Rest,
    Stairs,
    CycleTarget,
    Attack,
}

public static class KeyActionExtensions
{
    /// <summary>The direction a movement action moves, or null for any other action.</summary>
    public static Direction? Direction(this KeyAction action) => action switch
    {
        KeyAction.MoveNorth => Core.Direction.North,
        KeyAction.MoveNorthEast => Core.Direction.NorthEast,
        KeyAction.MoveEast => Core.Direction.East,
        KeyAction.MoveSouthEast => Core.Direction.SouthEast,
        KeyAction.MoveSouth => Core.Direction.South,
        KeyAction.MoveSouthWest => Core.Direction.SouthWest,
        KeyAction.MoveWest => Core.Direction.West,
        KeyAction.MoveNorthWest => Core.Direction.NorthWest,
        _ => null,
    };
}
