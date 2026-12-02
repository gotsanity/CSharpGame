using Game.Tui.Input;
using Terminal.Gui.App;
using Terminal.Gui.Views;

namespace Game.Tui.Launch;

/// <summary>
/// Tells the player, before the world starts, which movement mode is in use and whether their keybindings file
/// was rejected.
/// </summary>
public static class StartupNotice
{
    public static string Text(bool chorded, KeyBindingsResult keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var bindings = keys.Bindings;
        string Keys(params KeyAction[] actions) => string.Join('/', actions.Select(a => KeyBindings.KeyName(bindings.KeyFor(a))));

        var orthogonal = Keys(KeyAction.MoveNorth, KeyAction.MoveWest, KeyAction.MoveSouth, KeyAction.MoveEast);
        var text = chorded
            ? "Chorded movement is on: your terminal reports key releases.\n"
              + $"Hold {orthogonal} to move, two at once for diagonals ({Keys(KeyAction.MoveNorth)}+{Keys(KeyAction.MoveEast)} is northeast)."
            : "Fallback movement is on: your terminal does not report key releases.\n"
              + $"{orthogonal} move, {Keys(KeyAction.MoveNorthWest, KeyAction.MoveNorthEast, KeyAction.MoveSouthWest, KeyAction.MoveSouthEast)} move diagonally.";

        if (keys.Errors.Count > 0)
        {
            text += "\n\nYour keybindings file was not used, so the default keys are in effect:\n"
                + string.Join('\n', keys.Errors.Select(error => $"• {error}"));
        }

        return text;
    }

    /// <summary>Shows the notice and waits for the player to dismiss it.</summary>
    internal static void Show(IApplication app, bool chorded, KeyBindingsResult keys)
    {
        var text = Text(chorded, keys);
        if (keys.Errors.Count > 0)
        {
            MessageBox.ErrorQuery(app, "Keys", text, "OK");
        }
        else
        {
            MessageBox.Query(app, "Movement", text, "OK");
        }
    }
}
