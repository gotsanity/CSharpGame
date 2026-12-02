using Game.Core;

namespace Game.Tui.Input;

/// <summary>A front-end screen a key can open. Opening one does not pause the world.</summary>
public enum Menu
{
    Inventory,
    Cast,
}

/// <summary>What one key event turned into: commands for the simulation, and menus for the front end to open.</summary>
public sealed record Translation(IReadOnlyList<Command> Commands, IReadOnlyList<Menu> Menus)
{
    public static Translation None { get; } = new([], []);

    public bool IsEmpty => Commands.Count == 0 && Menus.Count == 0;

    public static Translation Of(Command command) => new([command], []);

    public static Translation Open(Menu menu) => new([], [menu]);
}
