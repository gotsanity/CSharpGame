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
        foreach (var key in "GOHXRT\t")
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
            'O' => new OpenCloseCommand(5, Player),
            'H' => new HideCommand(5, Player),
            'X' => new SearchCommand(5, Player),
            'R' => new RestCommand(5, Player),
            'T' => new TakeStairsCommand(5, Player),
            '\t' => new CycleTargetCommand(5, Player),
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
        var translator = new InputTranslator(Player, terminalReportsKeyReleases: true);

        Assert.True(translator.Translate(KeyInput.Repeat('R'), tick: 0).IsEmpty);
        Assert.True(translator.Translate(KeyInput.Up('R'), tick: 0).IsEmpty);
        Assert.True(translator.Translate(KeyInput.Repeat('I'), tick: 0).IsEmpty);
    }

    [Fact]
    public void In_fallback_mode_a_held_action_key_acts_once()
    {
        var translator = new InputTranslator(Player, terminalReportsKeyReleases: false);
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
            new PickUpCommand(0, run.PlayerId), new OpenCloseCommand(0, run.PlayerId), new HideCommand(0, run.PlayerId),
            new SearchCommand(0, run.PlayerId), new RestCommand(0, run.PlayerId), new TakeStairsCommand(0, run.PlayerId),
            new CycleTargetCommand(0, run.PlayerId),
        ];

        foreach (var command in commands)
        {
            run.Submit(command);
        }

        run.Advance(1);
        Assert.Equal(commands, run.Record().Commands);
    }
}
