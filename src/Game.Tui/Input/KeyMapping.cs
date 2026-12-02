using Terminal.Gui.Input;

namespace Game.Tui.Input;

/// <summary>Adapts Terminal.Gui key events to <see cref="KeyInput"/>; the only place input touches Terminal.Gui.</summary>
internal static class KeyMapping
{
    public static KeyInput? ToKeyInput(Key key)
    {
        if (key.IsCtrl || key.IsAlt || !key.TryGetPrintableRune(out var rune) || !rune.IsBmp)
        {
            return null;
        }

        // Key repeat counts as another press: that is how fallback mode sees a held key.
        var transition = key.EventType == KeyEventType.Release ? KeyTransition.Up : KeyTransition.Down;
        return new KeyInput((char)rune.Value, transition);
    }
}
