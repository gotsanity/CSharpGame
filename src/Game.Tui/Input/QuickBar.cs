using Game.Core;

namespace Game.Tui.Input;

/// <summary>
/// Something a quick bar slot does when its key is pressed. Only the weapon attack exists so far; spells and items
/// join it with spellcasting (#19) and inventory.
/// </summary>
public abstract record QuickBarAction
{
    /// <summary>The command the slot's key sends for <paramref name="player"/> on <paramref name="tick"/>.</summary>
    public abstract Command CommandFor(CreatureId player, long tick);
}

/// <summary>Attack the current target with the equipped weapon.</summary>
public sealed record WeaponAttack : QuickBarAction
{
    public override Command CommandFor(CreatureId player, long tick) => new AttackCommand(tick, player);
}

/// <summary>
/// The quick bar: slots 1 to 9, on the keys 1 to 9, which are reserved for it and cannot be rebound
/// (<see cref="KeyBindings"/>). An empty slot's key does nothing.
/// </summary>
public sealed class QuickBar
{
    public const int SlotCount = 9;

    private readonly QuickBarAction?[] _slots;

    /// <param name="slots">What slots 1, 2, … do, in order; any not given are empty.</param>
    public QuickBar(IReadOnlyList<QuickBarAction?> slots)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(slots.Count, SlotCount, nameof(slots));
        _slots = new QuickBarAction?[SlotCount];
        for (var i = 0; i < slots.Count; i++)
        {
            _slots[i] = slots[i];
        }
    }

    /// <summary>The bar every run starts with: the weapon attack in slot 1, the rest empty.</summary>
    public static QuickBar Default { get; } = new([new WeaponAttack()]);

    /// <summary>What slot <paramref name="slot"/> (1 to 9) does; null when it is empty.</summary>
    public QuickBarAction? this[int slot]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(slot, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(slot, SlotCount);
            return _slots[slot - 1];
        }
    }

    /// <summary>The slot a key selects: 1 to 9 for the keys '1' to '9', otherwise null.</summary>
    public static int? SlotFor(char key) => key is >= '1' and <= '9' ? key - '0' : null;

    /// <summary>The command slot <paramref name="slot"/> sends, or null for an empty slot.</summary>
    public Command? CommandFor(int slot, CreatureId player, long tick) => this[slot]?.CommandFor(player, tick);
}
