using Terminal.Gui.Drivers;
using Terminal.Gui.Input;

namespace Game.Tui.Input;

/// <summary>Adapts Terminal.Gui key events to <see cref="KeyInput"/>; the only place input touches Terminal.Gui.</summary>
internal static class KeyMapping
{
    /// <summary>
    /// Whether the terminal reports key releases (and flags repeats): the kitty keyboard protocol's
    /// ReportEventTypes flag. Null while the driver has no answer from the terminal yet.
    /// </summary>
    public static bool? ReportsKeyReleases(IDriver? driver) =>
        driver?.KittyKeyboardCapabilities is not { } kitty
            ? null
            : kitty.IsSupported && kitty.Flags.HasFlag(KittyKeyboardFlags.ReportEventTypes);

    /// <param name="key">The key event.</param>
    /// <param name="released">
    /// True when the event came from a key-up handler: a release, whatever <see cref="Key.EventType"/> says.
    /// </param>
    public static KeyInput? ToKeyInput(Key key, bool released = false)
    {
        var transition = key.EventType switch
        {
            _ when released => KeyTransition.Up,
            KeyEventType.Release => KeyTransition.Up,
            KeyEventType.Repeat => KeyTransition.Repeat,
            _ => KeyTransition.Down,
        };

        // A release is never dropped, whatever modifiers were down when it came: losing one would strand a held
        // movement key. Ctrl or Alt chords are otherwise not game keys.
        if (transition == KeyTransition.Up)
        {
            key = key.NoCtrl.NoAlt.NoShift;
        }
        else if (key.IsCtrl || key.IsAlt)
        {
            return null;
        }

        // Tab is not printable, but it is bindable (cycle targets); Shift+Tab is not.
        if (key.KeyCode == KeyCode.Tab)
        {
            return new KeyInput('\t', transition);
        }

        if (!key.TryGetPrintableRune(out var rune) || !rune.IsBmp)
        {
            return null;
        }

        return new KeyInput((char)rune.Value, transition);
    }
}
