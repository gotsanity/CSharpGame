namespace Game.Core;

/// <summary>
/// A hand-built start for a run, in place of the floor its seed would generate: the floor, and the creatures
/// standing on it. The first creature is the player. Used for tests and fixed scenarios; a run created from a
/// setup records it, so <see cref="Run.Replay"/> still reproduces the run.
/// </summary>
public sealed record RunSetup(TileMap Map, ValueList<CreatureSetup> Creatures);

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
}
