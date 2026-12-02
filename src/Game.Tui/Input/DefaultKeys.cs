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

/// <summary>
/// The built-in key layout, the single source of every default binding. A keybindings file overrides it
/// action by action (<see cref="KeyBindings"/>).
/// </summary>
/// <remarks>Letters are upper case (translation ignores case); Space is <c>' '</c> and Tab is <c>'\t'</c>.</remarks>
public static class DefaultKeys
{
    public static IReadOnlyDictionary<KeyAction, char> Layout { get; } = new Dictionary<KeyAction, char>
    {
        [KeyAction.MoveNorth] = 'W',
        [KeyAction.MoveWest] = 'A',
        [KeyAction.MoveSouth] = 'S',
        [KeyAction.MoveEast] = 'D',
        [KeyAction.MoveNorthWest] = 'Q',
        [KeyAction.MoveNorthEast] = 'E',
        [KeyAction.MoveSouthWest] = 'Z',
        [KeyAction.MoveSouthEast] = 'C',
        [KeyAction.Pause] = ' ',
        [KeyAction.Inventory] = 'I',
        [KeyAction.Cast] = 'F',
        [KeyAction.PickUp] = 'G',
        [KeyAction.OpenClose] = 'O',
        [KeyAction.Hide] = 'H',
        [KeyAction.Search] = 'X',
        [KeyAction.Rest] = 'R',
        [KeyAction.Stairs] = 'T',
        [KeyAction.CycleTarget] = '\t',
    };
}
