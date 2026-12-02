using Game.Core;
using Game.Tui.Input;

namespace Game.Tests.Input;

/// <summary>Translation on terminals that report key releases and repeats (the kitty keyboard protocol).</summary>
public class KeyReleaseTranslationTests
{
    private static readonly CreatureId Player = new(1);

    private static InputTranslator WithReleases() => new(Player, terminalReportsKeyReleases: true);

    [Fact]
    public void Pause_then_a_quick_unpause_both_take_effect()
    {
        var translator = WithReleases();
        var commands = new List<Command>();

        commands.AddRange(translator.Translate(KeyInput.Down(' '), tick: 0));
        commands.AddRange(translator.Translate(KeyInput.Up(' '), tick: 1));
        commands.AddRange(translator.Translate(KeyInput.Down(' '), tick: 2));

        Assert.Equal([new TogglePauseCommand(0), new TogglePauseCommand(2)], commands);
    }

    [Fact]
    public void A_held_Space_reported_as_repeats_toggles_pause_only_once()
    {
        var translator = WithReleases();
        var commands = new List<Command>();

        commands.AddRange(translator.Translate(KeyInput.Down(' '), tick: 0));
        foreach (var tick in new long[] { 5, 6, 7, 20 })
        {
            commands.AddRange(translator.Translate(KeyInput.Repeat(' '), tick));
        }

        Assert.Equal([new TogglePauseCommand(0)], commands);
    }

    [Fact]
    public void Movement_keys_map_as_in_fallback_mode_until_chorded_movement_lands()
    {
        Assert.Equal([new MoveCommand(4, Player, Direction.NorthWest)], WithReleases().Translate(KeyInput.Down('q'), tick: 4));
    }
}
