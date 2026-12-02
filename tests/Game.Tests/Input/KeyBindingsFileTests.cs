using Game.Core;
using Game.Tui.Input;

namespace Game.Tests.Input;

/// <summary>Overriding the default keys from a keybindings file.</summary>
public class KeyBindingsFileTests
{
    private static readonly CreatureId Player = new(1);

    /// <summary>Every action moved to a key no default uses.</summary>
    private const string EveryActionRemapped = """
        {
          "moveNorth": "K", "moveNorthEast": "L", "moveEast": "M", "moveSouthEast": "N",
          "moveSouth": "U", "moveSouthWest": "B", "moveWest": "J", "moveNorthWest": "`",
          "pause": "P", "inventory": "V", "cast": "0", "pickUp": ";", "openClose": ",",
          "hide": ".", "search": "/", "rest": "[", "stairs": "]", "cycleTarget": "-",
          "attack": "="
        }
        """;

    public static TheoryData<char, char> RemappedKeys() => new()
    {
        // new key, old key
        { 'K', 'W' }, { 'L', 'E' }, { 'M', 'D' }, { 'N', 'C' }, { 'U', 'S' }, { 'B', 'Z' }, { 'J', 'A' }, { '`', 'Q' },
        { 'P', ' ' }, { 'V', 'I' }, { '0', 'F' }, { ';', 'G' }, { ',', 'O' }, { '.', 'H' }, { '/', 'X' }, { '[', 'R' },
        { ']', 'T' }, { '-', '\t' }, { '=', 'Y' },
    };

    [Theory]
    [MemberData(nameof(RemappedKeys))]
    public void A_file_can_override_every_binding(char newKey, char oldKey)
    {
        var bindings = Parsed(EveryActionRemapped);

        // What the old key did under the defaults, the new key does now; the old key does nothing.
        var expected = new InputTranslator(Player, chorded: false).Translate(KeyInput.Down(oldKey), tick: 9);
        var remapped = new InputTranslator(Player, chorded: false, bindings);

        Assert.False(expected.IsEmpty);
        var actual = remapped.Translate(KeyInput.Down(newKey), tick: 9);
        Assert.Equal(expected.Commands, actual.Commands);
        Assert.Equal(expected.Menus, actual.Menus);
        Assert.False(new InputTranslator(Player, chorded: false, bindings).Translate(KeyInput.Down(oldKey), tick: 9).Bound);
    }

    [Fact]
    public void Remapped_movement_keys_chord()
    {
        var translator = new InputTranslator(Player, chorded: true, Parsed(EveryActionRemapped));
        translator.Translate(KeyInput.Down('k'), tick: 0);

        Assert.Equal([new MoveCommand(1, Player, Direction.NorthEast)], translator.Translate(KeyInput.Down('m'), tick: 1).Commands);
        Assert.Empty(translator.Translate(KeyInput.Down('D'), tick: 2).Commands);
    }

    [Fact]
    public void The_help_text_names_the_remapped_keys()
    {
        var bindings = Parsed(EveryActionRemapped);

        Assert.Equal("K/J/U/M move · `/L/B/N diagonals · P pause", bindings.HelpText(chorded: false));
    }

    [Fact]
    public void A_file_overrides_only_the_actions_it_names()
    {
        var bindings = Parsed("""{ "inventory": "b" }""");

        Assert.Equal('B', bindings.KeyFor(KeyAction.Inventory));
        Assert.Equal('W', bindings.KeyFor(KeyAction.MoveNorth));
        Assert.Equal('\t', bindings.KeyFor(KeyAction.CycleTarget));
        Assert.Null(bindings.ActionFor('I'));
    }

    [Fact]
    public void Two_actions_may_swap_keys()
    {
        var bindings = Parsed("""{ "search": "H", "hide": "X" }""");

        Assert.Equal(KeyAction.Search, bindings.ActionFor('h'));
        Assert.Equal(KeyAction.Hide, bindings.ActionFor('x'));
    }

    [Fact]
    public void Space_and_Tab_are_named_keys()
    {
        var bindings = Parsed("""{ "cycleTarget": "space", "pause": "Tab" }""");

        Assert.Equal(KeyAction.CycleTarget, bindings.ActionFor(' '));
        Assert.Equal(KeyAction.Pause, bindings.ActionFor('\t'));
        Assert.Equal("W/A/S/D move · Q/E/Z/C diagonals · Tab pause", bindings.HelpText(chorded: false));
    }

    [Fact]
    public void Comments_and_trailing_commas_are_allowed()
    {
        var bindings = Parsed("""
            {
              // Rest on the left hand.
              "rest": "V",
            }
            """);

        Assert.Equal('V', bindings.KeyFor(KeyAction.Rest));
    }

    [Theory]
    [InlineData("""{ "inventory": "I" """, "not valid JSON")]
    [InlineData("""[ "W" ]""", "must be a JSON object")]
    [InlineData("""{ "jump": "J" }""", "\"jump\" is not an action")]
    [InlineData("""{ "inventory": 7 }""", "\"inventory\" must be a key name in quotes")]
    [InlineData("""{ "inventory": "Ctrl+I" }""", "\"Ctrl+I\" is not a key")]
    [InlineData("""{ "inventory": "" }""", "\"\" is not a key")]
    [InlineData("""{ "inventory": "K", "inventory": "L" }""", "\"inventory\" is bound more than once")]
    [InlineData("""{ "inventory": "W" }""", "W is bound to both moveNorth and inventory")]
    [InlineData("""{ "rest": "K", "hide": "k" }""", "K is bound to both hide and rest")]
    [InlineData("""{ "inventory": "1" }""", "1 is reserved for the quick bar")]
    [InlineData("""{ "rest": "9" }""", "9 is reserved for the quick bar")]
    public void An_invalid_file_is_reported_and_the_defaults_kept(string json, string expectedError)
    {
        var result = KeyBindings.Parse(json);

        Assert.Contains(result.Errors, error => error.Contains(expectedError, StringComparison.Ordinal));
        Assert.Same(KeyBindings.Default, result.Bindings);
    }

    [Fact]
    public void Every_problem_in_a_file_is_reported_at_once()
    {
        var result = KeyBindings.Parse("""{ "jump": "J", "inventory": "Ctrl+I", "rest": "W" }""");

        Assert.Equal(3, result.Errors.Count);
        Assert.Contains(result.Errors, error => error.Contains("W is bound to both moveNorth and rest", StringComparison.Ordinal));
    }

    [Fact]
    public void Invalid_JSON_is_reported_with_its_line()
    {
        var result = KeyBindings.Parse("{\n  \"inventory\": \"I\"\n  \"cast\": \"F\"\n}");

        Assert.Contains(result.Errors, error => error.Contains("line 3", StringComparison.Ordinal));
    }

    [Fact]
    public void A_missing_file_means_the_defaults()
    {
        var result = KeyBindings.Load(Path.Combine(Path.GetTempPath(), $"no-such-dir-{Environment.ProcessId}", "keybindings.json"));

        Assert.Empty(result.Errors);
        Assert.Same(KeyBindings.Default, result.Bindings);
    }

    [Fact]
    public void A_file_on_disk_is_loaded_and_its_errors_name_it()
    {
        var path = Path.Combine(Path.GetTempPath(), $"keybindings-{Environment.ProcessId}-{Environment.CurrentManagedThreadId}.json");
        try
        {
            File.WriteAllText(path, """{ "rest": "V" }""");
            Assert.Equal('V', KeyBindings.Load(path).Bindings.KeyFor(KeyAction.Rest));

            File.WriteAllText(path, """{ "rest": "Ctrl+V" }""");
            Assert.All(KeyBindings.Load(path).Errors, error => Assert.StartsWith(path, error, StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Without_a_user_config_folder_there_is_no_keybindings_file()
    {
        Assert.Null(KeyBindings.FileIn(""));
        Assert.Equal(Path.Combine("config", "CSharpGame", "keybindings.json"), KeyBindings.FileIn("config"));
    }

    private static KeyBindings Parsed(string json)
    {
        var result = KeyBindings.Parse(json);
        Assert.Empty(result.Errors);
        return result.Bindings;
    }
}
