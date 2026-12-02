namespace Game.Tui.Input;

public enum KeyTransition
{
    /// <summary>A key went down. In fallback mode, key repeat also arrives as Down.</summary>
    Down,

    /// <summary>Key repeat from a held key, on terminals that flag repeats.</summary>
    Repeat,

    /// <summary>A key was released; only terminals that report releases send these.</summary>
    Up,
}

/// <summary>
/// A key event in front-end-neutral form, so input translation can be tested without a terminal.
/// Printable keys are their character; Space is <c>' '</c> and Tab is <c>'\t'</c>.
/// </summary>
public readonly record struct KeyInput(char Key, KeyTransition Transition)
{
    public static KeyInput Down(char key) => new(key, KeyTransition.Down);

    public static KeyInput Repeat(char key) => new(key, KeyTransition.Repeat);

    public static KeyInput Up(char key) => new(key, KeyTransition.Up);
}
