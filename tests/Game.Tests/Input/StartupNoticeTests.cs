using Game.Tui.Input;
using Game.Tui.Launch;

namespace Game.Tests.Input;

/// <summary>What the player is told at startup about movement and their keybindings file.</summary>
public class StartupNoticeTests
{
    [Fact]
    public void Chord_mode_is_announced()
    {
        var notice = StartupNotice.Text(chorded: true, new KeyBindingsResult(KeyBindings.Default, []));

        Assert.Equal(
            "Chorded movement is on: your terminal reports key releases.\nHold W/A/S/D to move, two at once for diagonals (W+D is northeast).",
            notice);
    }

    [Fact]
    public void Fallback_mode_is_announced()
    {
        var notice = StartupNotice.Text(chorded: false, new KeyBindingsResult(KeyBindings.Default, []));

        Assert.Equal(
            "Fallback movement is on: your terminal does not report key releases.\nW/A/S/D move, Q/E/Z/C move diagonally.",
            notice);
    }

    [Fact]
    public void The_announcement_names_remapped_keys()
    {
        var bindings = KeyBindings.Parse("""{ "moveNorth": "K", "moveEast": "L" }""").Bindings;

        Assert.Contains("Hold K/A/S/L to move, two at once for diagonals (K+L is northeast).", StartupNotice.Text(chorded: true, new KeyBindingsResult(bindings, [])));
    }

    [Fact]
    public void Keybindings_file_errors_are_listed_after_the_movement_mode()
    {
        var notice = StartupNotice.Text(chorded: false, KeyBindings.Parse("""{ "jump": "J" }"""));

        Assert.StartsWith("Fallback movement is on", notice, StringComparison.Ordinal);
        Assert.Contains("\n\nYour keybindings file was not used, so the default keys are in effect:\n", notice, StringComparison.Ordinal);
        Assert.Contains("\"jump\" is not an action", notice, StringComparison.Ordinal);
    }
}
