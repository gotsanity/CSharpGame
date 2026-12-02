using Game.Core;
using Game.Tui.Input;

namespace Game.Tests.Input;

/// <summary>The quick bar keys 1 to 9: slot 1 starts as a weapon attack on the current target; the rest start empty.</summary>
public class QuickBarTests
{
    private static readonly CreatureId Player = new(1);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Key_1_attacks_the_current_target_with_the_equipped_weapon(bool chorded)
    {
        var translation = new InputTranslator(Player, chorded).Translate(KeyInput.Down('1'), tick: 5);

        Assert.Equal([new AttackCommand(5, Player)], translation.Commands);
        Assert.Empty(translation.Menus);
    }

    [Theory]
    [InlineData('2')]
    [InlineData('5')]
    [InlineData('9')]
    public void Empty_slots_do_nothing_but_their_keys_still_belong_to_the_game(char key)
    {
        var translation = new InputTranslator(Player, chorded: false).Translate(KeyInput.Down(key), tick: 5);

        Assert.True(translation.IsEmpty);
        Assert.True(translation.Bound);
    }

    [Fact]
    public void The_default_quick_bar_has_the_weapon_attack_in_slot_1_and_nothing_else()
    {
        var bar = QuickBar.Default;

        Assert.Equal(9, QuickBar.SlotCount);
        Assert.IsType<WeaponAttack>(bar[1]);
        Assert.All(Enumerable.Range(2, 8), slot => Assert.Null(bar[slot]));
    }

    [Fact]
    public void A_held_slot_key_attacks_once_per_press_not_once_per_repeat()
    {
        var fallback = new InputTranslator(Player, chorded: false);
        var commands = new List<Command>();
        foreach (var tick in new long[] { 0, 2, 4 })
        {
            commands.AddRange(fallback.Translate(KeyInput.Down('1'), tick).Commands);
        }

        var chorded = new InputTranslator(Player, chorded: true);
        commands.AddRange(chorded.Translate(KeyInput.Down('1'), tick: 10).Commands);
        commands.AddRange(chorded.Translate(KeyInput.Repeat('1'), tick: 11).Commands);
        commands.AddRange(chorded.Translate(KeyInput.Up('1'), tick: 12).Commands);

        Assert.Equal([new AttackCommand(0, Player), new AttackCommand(10, Player)], commands);
    }

    [Fact]
    public void The_quick_bar_keys_cannot_be_rebound()
    {
        var result = KeyBindings.Parse("""{ "hide": "1" }""");

        Assert.NotEmpty(result.Errors);
        Assert.Equal('H', result.Bindings.KeyFor(KeyAction.Hide));
    }
}
