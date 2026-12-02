using Game.Core;

namespace Game.Tui.Input;

/// <summary>What one key event turned into: commands for the simulation, and menus for the front end to open.</summary>
/// <param name="Bound">
/// Whether the key is bound to an action. A bound key's events all belong to the game, even those that do
/// nothing (releases, repeats), so the front end must not also act on them.
/// </param>
public sealed record Translation(IReadOnlyList<Command> Commands, IReadOnlyList<Menu> Menus, bool Bound = true)
{
    /// <summary>A key that is not bound to anything.</summary>
    public static Translation Unbound { get; } = new([], [], Bound: false);

    /// <summary>A bound key whose event does nothing, such as a repeat or a release.</summary>
    public static Translation Nothing { get; } = new([], []);

    public bool IsEmpty => Commands.Count == 0 && Menus.Count == 0;

    public static Translation Of(Command command) => new([command], []);

    public static Translation Open(Menu menu) => new([], [menu]);
}
