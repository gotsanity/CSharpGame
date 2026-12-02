namespace Game.Tui.Input;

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

        // Every letter near the movement keys already has a default; 1 to 9 belong to the quick bar.
        [KeyAction.Attack] = 'Y',
    };
}
