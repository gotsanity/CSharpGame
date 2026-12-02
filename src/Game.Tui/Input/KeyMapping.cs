using Terminal.Gui.Drivers;
using Terminal.Gui.Input;

namespace Game.Tui.Input;

/// <summary>Adapts Terminal.Gui key events to <see cref="KeyInput"/>; the only place input touches Terminal.Gui.</summary>
internal static class KeyMapping
{
    /// <summary>
    /// Whether the terminal reports key releases (and flags repeats): the kitty keyboard protocol's
    /// ReportEventTypes flag. Without it the translator runs in fallback mode.
    /// </summary>
    public static bool TerminalReportsKeyReleases(IDriver? driver) =>
        driver?.KittyKeyboardCapabilities is { IsSupported: true } kitty
        && kitty.Flags.HasFlag(KittyKeyboardFlags.ReportEventTypes);

    public static KeyInput? ToKeyInput(Key key)
    {
        var transition = key.EventType switch
        {
            KeyEventType.Release => KeyTransition.Up,
            KeyEventType.Repeat => KeyTransition.Repeat,
            _ => KeyTransition.Down,
        };

        // Tab is not printable, but it is bindable (cycle targets); Shift+Tab and other modified Tabs are not.
        if (key.KeyCode == KeyCode.Tab)
        {
            return new KeyInput('	', transition);
        }

        if (key.IsCtrl || key.IsAlt || !key.TryGetPrintableRune(out var rune) || !rune.IsBmp)
        {
            return null;
        }

        return new KeyInput((char)rune.Value, transition);
    }
}
