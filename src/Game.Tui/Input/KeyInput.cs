namespace Game.Tui.Input;

public enum KeyTransition
{
    Down,
    Up,
}

/// <summary>
/// A key event in front-end-neutral form, so input translation can be tested without a terminal.
/// Printable keys are their character; Space is <c>' '</c>.
/// </summary>
public readonly record struct KeyInput(char Key, KeyTransition Transition)
{
    public static KeyInput Down(char key) => new(key, KeyTransition.Down);

    public static KeyInput Up(char key) => new(key, KeyTransition.Up);
}
