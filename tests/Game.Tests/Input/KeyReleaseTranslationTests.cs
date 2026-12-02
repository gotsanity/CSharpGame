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

        commands.AddRange(translator.Translate(KeyInput.Down(' '), tick: 0).Commands);
        commands.AddRange(translator.Translate(KeyInput.Up(' '), tick: 1).Commands);
        commands.AddRange(translator.Translate(KeyInput.Down(' '), tick: 2).Commands);

        Assert.Equal([new TogglePauseCommand(0), new TogglePauseCommand(2)], commands);
    }

    [Fact]
    public void A_held_Space_reported_as_repeats_toggles_pause_only_once()
    {
        var translator = WithReleases();
        var commands = new List<Command>();

        commands.AddRange(translator.Translate(KeyInput.Down(' '), tick: 0).Commands);
        foreach (var tick in new long[] { 5, 6, 7, 20 })
        {
            commands.AddRange(translator.Translate(KeyInput.Repeat(' '), tick).Commands);
        }

        Assert.Equal([new TogglePauseCommand(0)], commands);
    }
}
