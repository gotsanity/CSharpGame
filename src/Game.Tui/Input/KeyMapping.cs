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
        if (key.IsCtrl || key.IsAlt || !key.TryGetPrintableRune(out var rune) || !rune.IsBmp)
        {
            return null;
        }

        var transition = key.EventType switch
        {
            KeyEventType.Release => KeyTransition.Up,
            KeyEventType.Repeat => KeyTransition.Repeat,
            _ => KeyTransition.Down,
        };
        return new KeyInput((char)rune.Value, transition);
    }
}
