namespace Game.Core;

/// <summary>
/// A hand-built start for a run, in place of the floor its seed would generate: the floor, and the creatures
/// standing on it. The first creature is the player. Used for tests and fixed scenarios; a run created from a
/// setup records it, so <see cref="Run.Replay"/> still reproduces the run.
/// </summary>
public sealed record RunSetup(TileMap Map, ValueList<CreatureSetup> Creatures)
{
    /// <summary>Which of <see cref="Creatures"/> is the player (and plays a run's created character, if it has one).</summary>
    public const int PlayerIndex = 0;
}

/// <summary>One creature of a <see cref="RunSetup"/>.</summary>
/// <param name="Position">The floor tile it starts on.</param>
public sealed record CreatureSetup(Position Position)
{
    /// <summary>Walking speed in feet per 6-second round.</summary>
    public int SpeedFeet { get; init; } = 30;

    /// <summary>How far darkvision reaches, in feet; 0 for none.</summary>
    public int DarkvisionFeet { get; init; }

    /// <summary>Whether it starts carrying a freshly lit torch.</summary>
    public bool CarriesLitTorch { get; init; }

    /// <summary>
    /// The monster it is, hostile to the player and fighting with the stat block's AC, hit points and first melee
    /// attack; null for the player, or a creature that fights with the player's loadout and is not hostile.
    /// </summary>
    public MonsterDefinition? Monster { get; init; }
}
