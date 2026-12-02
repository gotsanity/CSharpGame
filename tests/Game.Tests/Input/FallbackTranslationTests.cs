using Game.Core;
using Game.Tui.Input;

namespace Game.Tests.Input;

public class FallbackTranslationTests
{
    private static readonly CreatureId Player = new(1);

    private static InputTranslator Fallback() => new(Player, chorded: false);

    [Theory]
    [InlineData('W', Direction.North)]
    [InlineData('A', Direction.West)]
    [InlineData('S', Direction.South)]
    [InlineData('D', Direction.East)]
    [InlineData('Q', Direction.NorthWest)]
    [InlineData('E', Direction.NorthEast)]
    [InlineData('Z', Direction.SouthWest)]
    [InlineData('C', Direction.SouthEast)]
    public void Movement_keys_map_to_the_eight_directions(char key, Direction expected)
    {
        Assert.Equal([new MoveCommand(12, Player, expected)], Fallback().Translate(KeyInput.Down(key), tick: 12).Commands);
        Assert.Equal([new MoveCommand(12, Player, expected)], Fallback().Translate(KeyInput.Down(char.ToLowerInvariant(key)), tick: 12).Commands);
    }

    [Fact]
    public void The_help_text_names_the_fallback_keys()
    {
        Assert.Equal("W/A/S/D move · Q/E/Z/C diagonals · Space pause", KeyBindings.Default.HelpText(chorded: false));
    }

    [Fact]
    public void Space_toggles_pause()
    {
        Assert.Equal([new TogglePauseCommand(7)], Fallback().Translate(KeyInput.Down(' '), tick: 7).Commands);
    }

    [Fact]
    public void Unbound_keys_and_key_releases_produce_no_commands()
    {
        var translator = Fallback();

        Assert.Empty(translator.Translate(KeyInput.Down('K'), tick: 0).Commands);
        Assert.Empty(translator.Translate(KeyInput.Up('W'), tick: 0).Commands);
        Assert.Empty(translator.Translate(KeyInput.Up(' '), tick: 0).Commands);
    }

    [Fact]
    public void A_tapped_move_key_stops_once_it_stops_repeating()
    {
        var translator = Fallback();
        translator.Translate(KeyInput.Down('D'), tick: 100);

        Assert.Empty(translator.Update(tick: 100 + InputTranslator.FallbackHoldTicks - 1));
        Assert.Equal([new StopCommand(106, Player)], translator.Update(tick: 100 + InputTranslator.FallbackHoldTicks));
        Assert.Empty(translator.Update(tick: 200));
    }

    [Fact]
    public void Key_repeats_keep_a_move_held()
    {
        var translator = Fallback();
        var commands = new List<Command>();

        // The OS repeats a held key: a first press, a pause, then a steady stream of repeats.
        foreach (var tick in new long[] { 0, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15 })
        {
            commands.AddRange(translator.Update(tick));
            commands.AddRange(translator.Translate(KeyInput.Down('W'), tick).Commands);
        }

        Assert.DoesNotContain(commands, c => c is StopCommand);
        Assert.Equal([new StopCommand(21, Player)], translator.Update(tick: 21));
    }

    [Fact]
    public void A_held_Space_toggles_pause_only_once()
    {
        var translator = Fallback();
        var commands = new List<Command>();

        foreach (var tick in new long[] { 0, 5, 6, 7, 8, 9, 10 })
        {
            commands.AddRange(translator.Translate(KeyInput.Down(' '), tick).Commands);
        }

        Assert.Equal([new TogglePauseCommand(0)], commands);
        Assert.Equal([new TogglePauseCommand(30)], translator.Translate(KeyInput.Down(' '), tick: 30).Commands);
    }

    [Fact]
    public void Releasing_everything_stops_a_held_move()
    {
        var translator = Fallback();
        translator.Translate(KeyInput.Down('D'), tick: 0);

        Assert.Equal([new StopCommand(2, Player)], translator.ReleaseAll(tick: 2));
        Assert.Empty(translator.Update(tick: 20));
        Assert.Empty(translator.ReleaseAll(tick: 21));
    }

    [Theory]
    [InlineData(KeyTransition.Up)]
    [InlineData(KeyTransition.Repeat)]
    public void A_key_release_or_flagged_repeat_switches_to_chord_mode(KeyTransition transition)
    {
        var translator = Fallback();
        Assert.False(translator.Chorded);

        translator.Translate(new KeyInput('K', transition), tick: 0);

        Assert.True(translator.Chorded);
        translator.Translate(KeyInput.Down('W'), tick: 1);
        Assert.Equal([new MoveCommand(2, Player, Direction.NorthEast)], translator.Translate(KeyInput.Down('D'), tick: 2).Commands);
        Assert.Empty(translator.Update(tick: 50));
    }

    [Fact]
    public void After_the_switch_only_the_held_move_key_or_one_that_changes_the_heading_stops_the_move()
    {
        var translator = Fallback();
        translator.Translate(KeyInput.Down('D'), tick: 0);

        // The release that proves releases are reported is of a key never seen going down.
        Assert.Empty(translator.Translate(KeyInput.Up('W'), tick: 1).Commands);
        Assert.Empty(translator.Translate(KeyInput.Up('K'), tick: 2).Commands);
        Assert.Empty(translator.Update(tick: 30));
        Assert.Equal([new MoveCommand(31, Player, Direction.NorthEast)], translator.Translate(KeyInput.Down('W'), tick: 31).Commands);
        Assert.Equal([new MoveCommand(32, Player, Direction.North)], translator.Translate(KeyInput.Up('D'), tick: 32).Commands);
    }

    [Fact]
    public void After_the_switch_the_held_move_key_repeating_as_presses_is_not_a_new_press()
    {
        var translator = Fallback();
        translator.Translate(KeyInput.Down('D'), tick: 0);
        translator.Translate(KeyInput.Up('K'), tick: 1);

        Assert.Empty(translator.Translate(KeyInput.Down('D'), tick: 2).Commands);
        Assert.Equal([new StopCommand(3, Player)], translator.Translate(KeyInput.Up('D'), tick: 3).Commands);
    }

    [Fact]
    public void A_move_held_when_the_mode_switches_stops_on_its_release()
    {
        var translator = Fallback();
        translator.Translate(KeyInput.Down('W'), tick: 0);

        Assert.Empty(translator.Translate(KeyInput.Repeat('W'), tick: 5).Commands);
        Assert.Empty(translator.Update(tick: 30));
        Assert.Equal([new StopCommand(31, Player)], translator.Translate(KeyInput.Up('W'), tick: 31).Commands);
    }
}
