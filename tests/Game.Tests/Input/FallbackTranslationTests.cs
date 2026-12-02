using Game.Core;
using Game.Tui.Input;

namespace Game.Tests.Input;

public class FallbackTranslationTests
{
    private static readonly CreatureId Player = new(1);

    private static InputTranslator Fallback() => new(Player, terminalReportsKeyReleases: false);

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
    public void The_help_text_names_the_keys_the_translator_uses()
    {
        Assert.Equal("W/A/S/D move · Q/E/Z/C diagonals · Space pause", FallbackKeys.HelpText);
        Assert.All(FallbackKeys.Moves, binding =>
            Assert.Equal([new MoveCommand(0, Player, binding.Direction)], Fallback().Translate(KeyInput.Down(binding.Key), tick: 0).Commands));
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

        Assert.Empty(translator.Translate(KeyInput.Down('X'), tick: 0).Commands);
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
}
