using Game.Core;
using Game.Tui.Input;

namespace Game.Tests.Input;

/// <summary>Chord mode: terminals that report key releases, where held W/A/S/D keys add up to a direction.</summary>
public class ChordTranslationTests
{
    private static readonly CreatureId Player = new(1);

    private static InputTranslator Chorded() => new(Player, chorded: true);

    [Theory]
    [InlineData('W', Direction.North)]
    [InlineData('A', Direction.West)]
    [InlineData('S', Direction.South)]
    [InlineData('D', Direction.East)]
    public void Holding_a_key_moves_continuously_and_releasing_it_stops(char key, Direction expected)
    {
        var translator = Chorded();

        Assert.Equal([new MoveCommand(10, Player, expected)], translator.Translate(KeyInput.Down(key), tick: 10).Commands);
        foreach (var tick in new long[] { 11, 12, 30, 90 })
        {
            Assert.Empty(translator.Update(tick));
            Assert.Empty(translator.Translate(KeyInput.Repeat(key), tick).Commands);
        }

        Assert.Equal([new StopCommand(95, Player)], translator.Translate(KeyInput.Up(key), tick: 95).Commands);
    }

    [Fact]
    public void A_held_key_keeps_moving_without_repeats()
    {
        var translator = Chorded();
        translator.Translate(KeyInput.Down('w'), tick: 0);

        for (long tick = 1; tick < 600; tick++)
        {
            Assert.Empty(translator.Update(tick));
        }
    }

    [Theory]
    [InlineData('W', 'D', Direction.NorthEast)]
    [InlineData('W', 'A', Direction.NorthWest)]
    [InlineData('S', 'D', Direction.SouthEast)]
    [InlineData('S', 'A', Direction.SouthWest)]
    [InlineData('D', 'W', Direction.NorthEast)]
    public void Two_held_keys_move_diagonally(char first, char second, Direction expected)
    {
        var translator = Chorded();
        translator.Translate(KeyInput.Down(first), tick: 3);

        Assert.Equal([new MoveCommand(3, Player, expected)], translator.Translate(KeyInput.Down(second), tick: 3).Commands);
    }

    [Fact]
    public void Releasing_one_key_of_a_diagonal_returns_to_the_other_direction()
    {
        var translator = Chorded();
        translator.Translate(KeyInput.Down('W'), tick: 0);
        translator.Translate(KeyInput.Down('D'), tick: 1);

        Assert.Equal([new MoveCommand(20, Player, Direction.North)], translator.Translate(KeyInput.Up('D'), tick: 20).Commands);
        Assert.Equal([new StopCommand(25, Player)], translator.Translate(KeyInput.Up('W'), tick: 25).Commands);
    }

    [Fact]
    public void Opposing_keys_cancel()
    {
        var translator = Chorded();
        translator.Translate(KeyInput.Down('W'), tick: 0);

        Assert.Equal([new StopCommand(2, Player)], translator.Translate(KeyInput.Down('S'), tick: 2).Commands);
        Assert.Equal([new MoveCommand(4, Player, Direction.East)], translator.Translate(KeyInput.Down('D'), tick: 4).Commands);
        Assert.Equal([new MoveCommand(6, Player, Direction.SouthEast)], translator.Translate(KeyInput.Up('W'), tick: 6).Commands);
    }

    [Fact]
    public void Releasing_a_key_that_is_not_held_does_nothing()
    {
        var translator = Chorded();

        Assert.Empty(translator.Translate(KeyInput.Up('W'), tick: 0).Commands);
        translator.Translate(KeyInput.Down('D'), tick: 1);
        Assert.Empty(translator.Translate(KeyInput.Up('A'), tick: 2).Commands);
    }

    [Fact]
    public void Shifted_and_unshifted_reports_of_a_key_are_the_same_key()
    {
        var translator = Chorded();
        translator.Translate(KeyInput.Down('w'), tick: 0);

        Assert.Equal([new StopCommand(1, Player)], translator.Translate(KeyInput.Up('W'), tick: 1).Commands);
    }

    [Fact]
    public void Diagonal_keys_also_add_to_the_held_direction()
    {
        var translator = Chorded();

        Assert.Equal([new MoveCommand(0, Player, Direction.NorthWest)], translator.Translate(KeyInput.Down('q'), tick: 0).Commands);
        Assert.Equal([new MoveCommand(1, Player, Direction.North)], translator.Translate(KeyInput.Down('D'), tick: 1).Commands);
    }

    [Fact]
    public void Releasing_everything_stops_and_forgets_the_held_keys()
    {
        var translator = Chorded();
        translator.Translate(KeyInput.Down('W'), tick: 0);
        translator.Translate(KeyInput.Down('D'), tick: 0);

        Assert.Equal([new StopCommand(5, Player)], translator.ReleaseAll(tick: 5));

        // The real releases, if they ever arrive, change nothing; a fresh press starts from scratch.
        Assert.Empty(translator.Translate(KeyInput.Up('W'), tick: 6).Commands);
        Assert.Equal([new MoveCommand(7, Player, Direction.East)], translator.Translate(KeyInput.Down('D'), tick: 7).Commands);
    }

    [Fact]
    public void Releasing_everything_when_nothing_is_held_does_nothing()
    {
        var translator = Chorded();
        Assert.Empty(translator.ReleaseAll(tick: 0));

        translator.Translate(KeyInput.Down('W'), tick: 1);
        translator.Translate(KeyInput.Down('S'), tick: 1);
        Assert.Empty(translator.ReleaseAll(tick: 2));
    }

    [Fact]
    public void An_unflagged_repeat_of_a_held_key_is_still_a_repeat()
    {
        // Some drivers report releases but send autorepeat as fresh presses.
        var translator = Chorded();
        var commands = new List<Command>();
        foreach (var tick in new long[] { 0, 5, 6, 7, 8 })
        {
            commands.AddRange(translator.Translate(KeyInput.Down(' '), tick).Commands);
            commands.AddRange(translator.Translate(KeyInput.Down('x'), tick).Commands);
        }

        Assert.Equal([new TogglePauseCommand(0), new SearchCommand(0, Player)], commands);

        // Released, the next press counts again, however soon it comes.
        translator.Translate(KeyInput.Up(' '), tick: 9);
        Assert.Equal([new TogglePauseCommand(9)], translator.Translate(KeyInput.Down(' '), tick: 9).Commands);
    }

    [Fact]
    public void Releasing_everything_forgets_which_keys_are_down()
    {
        var translator = Chorded();
        translator.Translate(KeyInput.Down('X'), tick: 0);
        translator.ReleaseAll(tick: 1);

        Assert.Equal([new SearchCommand(2, Player)], translator.Translate(KeyInput.Down('X'), tick: 2).Commands);
    }

    [Fact]
    public void The_help_text_explains_chording()
    {
        Assert.Equal("Hold W/A/S/D to move, two at once for diagonals · Space pause", KeyBindings.Default.HelpText(chorded: true));
    }
}
