using System.Text.Json;

namespace Game.Tui.Input;

/// <summary>Bindings read from a keybindings file, or the defaults and the reasons the file was rejected.</summary>
/// <param name="Bindings">The file's bindings, or <see cref="KeyBindings.Default"/> if it had any error.</param>
/// <param name="Errors">What was wrong with the file, one message per problem; empty if nothing was.</param>
public sealed record KeyBindingsResult(KeyBindings Bindings, IReadOnlyList<string> Errors);

/// <summary>
/// Which key does what: <see cref="DefaultKeys"/>, with any overrides from a keybindings file. Every action has
/// one key and no key serves two actions.
/// </summary>
/// <remarks>
/// A keybindings file is a JSON object from action names to key names, and only needs the actions it changes:
/// <code>{ "inventory": "B", "cycleTarget": "Space", "pause": "P" }</code>
/// Action names are the <see cref="KeyAction"/> names in camelCase (any case is accepted). A key name is a single
/// character (letters ignore case; 1 to 9 belong to the quick bar), <c>Space</c> or <c>Tab</c>. Comments and trailing commas are allowed. A file
/// with any error is rejected as a whole, so a half-applied layout never surprises the player.
/// </remarks>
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

    /// <summary>
    /// Where the game looks for the player's keybindings file, next to the rest of its user config; null if this
    /// system has no user config folder, in which case the defaults apply.
    /// </summary>
    public static string? DefaultPath { get; } = FileIn(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

    /// <summary>The keybindings file in a user config folder; null if there is no folder (an empty path).</summary>
    public static string? FileIn(string configFolder) =>
        string.IsNullOrEmpty(configFolder) ? null : Path.Combine(configFolder, "CSharpGame", "keybindings.json");

    /// <summary>
    /// Reads a keybindings file. A missing file means the defaults; an unreadable or invalid one means the
    /// defaults plus errors, each starting with the file's path.
    /// </summary>
    public static KeyBindingsResult Load(string path)
    {
        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return new KeyBindingsResult(Default, []);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new KeyBindingsResult(Default, [$"{path}: could not be read: {e.Message}"]);
        }

        var result = Parse(json);
        return result with { Errors = [.. result.Errors.Select(error => $"{path}: {error}")] };
    }

    /// <summary>Reads the text of a keybindings file; see the remarks on <see cref="KeyBindings"/>.</summary>
    public static KeyBindingsResult Parse(string json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            });
        }
        catch (JsonException e)
        {
            var where = e.LineNumber is { } line ? $" at line {line + 1}, column {e.BytePositionInLine + 1}" : "";
            return new KeyBindingsResult(Default, [$"not valid JSON{where}."]);
        }

        using (document)
        {
            return Parse(document.RootElement);
        }
    }

    /// <summary>An action's name in a keybindings file: the enum name in camelCase, e.g. "moveNorth".</summary>
    public static string ActionName(KeyAction action)
    {
        var name = action.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    /// <summary>Reads a key name as written in a keybindings file: a single character, "Space" or "Tab".</summary>
    public static bool TryParseKey(string name, out char key)
    {
        key = name switch
        {
            _ when name.Equals("Space", StringComparison.OrdinalIgnoreCase) => ' ',
            _ when name.Equals("Tab", StringComparison.OrdinalIgnoreCase) => '\t',
            [var c] when !char.IsWhiteSpace(c) && !char.IsControl(c) && !char.IsSurrogate(c) => Normalize(c),
            _ => '\0',
        };
        return key != '\0';
    }

    /// <summary>How a key is written, in help text and in a keybindings file: "W", "Space", "Tab".</summary>
    public static string KeyName(char key) => key switch
    {
        ' ' => "Space",
        '\t' => "Tab",
        _ => key.ToString(),
    };

    public char KeyFor(KeyAction action) => _keys[action];

    /// <summary>The action bound to a key, ignoring case; null if the key is unbound.</summary>
    public KeyAction? ActionFor(char key) => _actions.TryGetValue(Normalize(key), out var action) ? action : null;

    /// <summary>The movement and pause keys, for the status bar.</summary>
    public string HelpText(bool chorded)
    {
        var orthogonal = KeyNames(KeyAction.MoveNorth, KeyAction.MoveWest, KeyAction.MoveSouth, KeyAction.MoveEast);
        var pause = $"{KeyName(KeyFor(KeyAction.Pause))} pause";
        return chorded
            ? $"Hold {orthogonal} to move, two at once for diagonals · {pause}"
            : $"{orthogonal} move · {KeyNames(KeyAction.MoveNorthWest, KeyAction.MoveNorthEast, KeyAction.MoveSouthWest, KeyAction.MoveSouthEast)} diagonals · {pause}";
    }

    /// <summary>The keys for some actions as the player reads them, e.g. "W/A/S/D".</summary>
    public string KeyNames(params KeyAction[] actions) => string.Join('/', actions.Select(a => KeyName(KeyFor(a))));

    private static char Normalize(char key) => char.ToUpperInvariant(key);

    private static KeyBindingsResult Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return new KeyBindingsResult(Default, ["the keybindings file must be a JSON object, e.g. { \"inventory\": \"B\" }."]);
        }

        var errors = new List<string>();
        var keys = new Dictionary<KeyAction, char>(DefaultKeys.Layout);
        var named = new HashSet<KeyAction>();
        foreach (var property in root.EnumerateObject())
        {
            if (FindAction(property.Name) is not { } action)
            {
                var known = string.Join(", ", Enum.GetValues<KeyAction>().Select(ActionName));
                errors.Add($"\"{property.Name}\" is not an action. The actions are: {known}.");
                continue;
            }

            var actionName = ActionName(action);
            if (!named.Add(action))
            {
                errors.Add($"\"{actionName}\" is bound more than once.");
                continue;
            }

            if (property.Value.ValueKind != JsonValueKind.String)
            {
                errors.Add($"\"{actionName}\" must be a key name in quotes, e.g. \"B\", \"Space\" or \"Tab\".");
                continue;
            }

            var keyName = property.Value.GetString()!;
            if (!TryParseKey(keyName, out var key))
            {
                errors.Add($"\"{keyName}\" is not a key (for \"{actionName}\"). Use a single character, \"Space\" or \"Tab\".");
                continue;
            }

            if (key is >= '1' and <= '9')
            {
                errors.Add($"{key} is reserved for the quick bar (keys 1 to 9), so \"{actionName}\" cannot use it.");
                continue;
            }

            keys[action] = key;
        }

        // Among the keys that did parse; an action whose key was rejected keeps its default here.
        var clashes = keys.GroupBy(pair => pair.Value).Where(g => g.Count() > 1).OrderBy(g => g.Min(pair => pair.Key));
        foreach (var clash in clashes)
        {
            var actions = clash.Select(pair => pair.Key).Order().Select(ActionName).ToList();
            var who = actions.Count == 2 ? $"both {actions[0]} and {actions[1]}" : string.Join(", ", actions);
            errors.Add($"{KeyName(clash.Key)} is bound to {who}. Each key can do only one thing.");
        }

        return errors.Count == 0 ? new KeyBindingsResult(new KeyBindings(keys), []) : new KeyBindingsResult(Default, errors);
    }

    private static KeyAction? FindAction(string name)
    {
        foreach (var action in Enum.GetValues<KeyAction>())
        {
            if (ActionName(action).Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return action;
            }
        }

        return null;
    }
}
