namespace Game.Tui.Input;

/// <summary>
/// Which key does what: <see cref="DefaultKeys"/>, with any overrides from a keybindings file. Every action has
/// one key and no key serves two actions.
/// </summary>
public sealed class KeyBindings
{
    private readonly Dictionary<KeyAction, char> _keys;
    private readonly Dictionary<char, KeyAction> _actions;

    private KeyBindings(Dictionary<KeyAction, char> keys)
    {
        _keys = keys;
        _actions = keys.ToDictionary(pair => pair.Value, pair => pair.Key);
    }

    public static KeyBindings Default { get; } = new(new Dictionary<KeyAction, char>(DefaultKeys.Layout));

    public char KeyFor(KeyAction action) => _keys[action];

    /// <summary>The action bound to a key, ignoring case; null if the key is unbound.</summary>
    public KeyAction? ActionFor(char key) => _actions.TryGetValue(Normalize(key), out var action) ? action : null;

    /// <summary>The movement and pause keys, for the status bar.</summary>
    public string HelpText(bool chorded)
    {
        var orthogonal = Names(KeyAction.MoveNorth, KeyAction.MoveWest, KeyAction.MoveSouth, KeyAction.MoveEast);
        var pause = $"{KeyName(KeyFor(KeyAction.Pause))} pause";
        return chorded
            ? $"Hold {orthogonal} to move, two at once for diagonals · {pause}"
            : $"{orthogonal} move · {Names(KeyAction.MoveNorthWest, KeyAction.MoveNorthEast, KeyAction.MoveSouthWest, KeyAction.MoveSouthEast)} diagonals · {pause}";
    }

    /// <summary>How a key is written, in help text and in a keybindings file: "W", "Space", "Tab".</summary>
    public static string KeyName(char key) => key switch
    {
        ' ' => "Space",
        '\t' => "Tab",
        _ => key.ToString(),
    };

    private string Names(params KeyAction[] actions) => string.Join('/', actions.Select(a => KeyName(KeyFor(a))));

    private static char Normalize(char key) => char.ToUpperInvariant(key);
}
