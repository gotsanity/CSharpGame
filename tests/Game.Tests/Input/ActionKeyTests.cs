using Game.Core;
using Game.Tui.Input;

namespace Game.Tests.Input;

/// <summary>The single-key actions, which work the same in both movement modes.</summary>
public class ActionKeyTests
{
    private static readonly CreatureId Player = new(1);

    public static TheoryData<char, bool> KeysInBothModes()
    {
        var data = new TheoryData<char, bool>();
        foreach (var key in "GOHXRT\tY")
        {
            data.Add(key, false);
            data.Add(key, true);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(KeysInBothModes))]
    public void Action_keys_translate_to_their_commands(char key, bool chorded)
    {
        Command expected = key switch
        {
            'G' => new PickUpCommand(5, Player),
            'O' => new OpenCloseCommand(5, Player, Direction: null),
            'H' => new HideCommand(5, Player),
            'X' => new SearchCommand(5, Player),
            'R' => new RestCommand(5, Player, RestKind.Short),
            'T' => new TakeStairsCommand(5, Player),
            '\t' => new CycleTargetCommand(5, Player),
            'Y' => new AttackCommand(5, Player),
            _ => throw new ArgumentOutOfRangeException(nameof(key)),
        };

        var translation = new InputTranslator(Player, chorded).Translate(KeyInput.Down(key), tick: 5);

        Assert.Equal([expected], translation.Commands);
        Assert.Empty(translation.Menus);
    }

    [Theory]
    [InlineData('I', Menu.Inventory, false)]
    [InlineData('i', Menu.Inventory, true)]
    [InlineData('F', Menu.Cast, false)]
    [InlineData('f', Menu.Cast, true)]
    public void Inventory_and_cast_open_their_menus(char key, Menu expected, bool chorded)
    {
        var translation = new InputTranslator(Player, chorded).Translate(KeyInput.Down(key), tick: 5);

        Assert.Equal([expected], translation.Menus);
        Assert.Empty(translation.Commands);
    }

    [Fact]
    public void Action_keys_ignore_releases_and_flagged_repeats()
    {
        var translator = new InputTranslator(Player, chorded: true);

        Assert.True(translator.Translate(KeyInput.Repeat('R'), tick: 0).IsEmpty);
        Assert.True(translator.Translate(KeyInput.Up('R'), tick: 0).IsEmpty);
        Assert.True(translator.Translate(KeyInput.Repeat('I'), tick: 0).IsEmpty);
    }

    [Fact]
    public void Every_event_of_a_bound_key_is_claimed_even_when_it_does_nothing()
    {
        var translator = new InputTranslator(Player, chorded: true);

        // A Tab repeat must not fall through to the front end's own use of Tab (focus navigation).
        Assert.True(translator.Translate(KeyInput.Repeat('\t'), tick: 0).Bound);
        Assert.True(translator.Translate(KeyInput.Up('\t'), tick: 0).Bound);
        Assert.True(translator.Translate(KeyInput.Up('W'), tick: 0).Bound);
        Assert.True(translator.Translate(KeyInput.Down('R'), tick: 0).Bound);
        Assert.False(translator.Translate(KeyInput.Down('K'), tick: 0).Bound);
        Assert.False(translator.Translate(KeyInput.Repeat('K'), tick: 0).Bound);
    }

    [Fact]
    public void Open_or_close_aims_where_the_player_is_moving()
    {
        var translator = new InputTranslator(Player, chorded: true);
        translator.Translate(KeyInput.Down('D'), tick: 0);

        Assert.Equal([new OpenCloseCommand(1, Player, Direction.East)], translator.Translate(KeyInput.Down('O'), tick: 1).Commands);

        translator.Translate(KeyInput.Up('O'), tick: 2);
        translator.Translate(KeyInput.Up('D'), tick: 2);
        Assert.Equal([new OpenCloseCommand(3, Player, Direction: null)], translator.Translate(KeyInput.Down('O'), tick: 3).Commands);
    }

    [Fact]
    public void Open_or_close_in_fallback_mode_aims_along_a_held_move()
    {
        var translator = new InputTranslator(Player, chorded: false);
        translator.Translate(KeyInput.Down('Q'), tick: 0);

        Assert.Equal([new OpenCloseCommand(1, Player, Direction.NorthWest)], translator.Translate(KeyInput.Down('O'), tick: 1).Commands);
    }

    [Fact]
    public void A_run_rejects_an_open_or_close_or_rest_it_cannot_interpret()
    {
        var run = Run.Create(7);

        Assert.Throws<ArgumentOutOfRangeException>(() => run.Submit(new OpenCloseCommand(0, run.PlayerId, (Direction)99)));
        Assert.Throws<ArgumentOutOfRangeException>(() => run.Submit(new RestCommand(0, run.PlayerId, (RestKind)99)));
        Assert.Throws<ArgumentException>(() => run.Submit(new RestCommand(0, new CreatureId(999), RestKind.Short)));
    }

    [Fact]
    public void In_fallback_mode_a_held_action_key_acts_once()
    {
        var translator = new InputTranslator(Player, chorded: false);
        var commands = new List<Command>();

        foreach (var tick in new long[] { 0, 5, 6, 7, 8, 9, 10 })
        {
            commands.AddRange(translator.Translate(KeyInput.Down('X'), tick).Commands);
        }

        Assert.Equal([new SearchCommand(0, Player)], commands);
        Assert.Equal([new SearchCommand(30, Player)], translator.Translate(KeyInput.Down('X'), tick: 30).Commands);
    }

    [Fact]
    public void The_action_commands_are_accepted_by_a_run()
    {
        var run = Run.Create(7);
        Command[] commands =
        [
            new PickUpCommand(0, run.PlayerId), new OpenCloseCommand(0, run.PlayerId, Direction.East), new HideCommand(0, run.PlayerId),
            new SearchCommand(0, run.PlayerId), new RestCommand(0, run.PlayerId, RestKind.Long), new TakeStairsCommand(0, run.PlayerId),
            new CycleTargetCommand(0, run.PlayerId), new AttackCommand(0, run.PlayerId),
        ];

        foreach (var command in commands)
        {
            run.Submit(command);
        }

        run.Advance(1);
        Assert.Equal(commands, run.Record().Commands);
    }
}
