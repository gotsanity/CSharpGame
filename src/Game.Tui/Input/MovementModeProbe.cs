namespace Game.Tui.Input;

/// <summary>
/// Picks the movement mode at startup. The terminal's answer to the keyboard-protocol query arrives
/// asynchronously, so the front end polls this while the answer is unknown, for up to <see cref="Patience"/>.
/// </summary>
public static class MovementModeProbe
{
    /// <summary>How long to wait for the terminal to answer before settling on fallback mode.</summary>
    public static TimeSpan Patience { get; } = TimeSpan.FromMilliseconds(500);

    /// <param name="reportsKeyReleases">What the terminal has said about key releases so far; null if nothing yet.</param>
    /// <param name="waited">How long the front end has waited for the answer.</param>
    /// <returns>True for chord mode, false for fallback mode, or null to keep waiting.</returns>
    public static bool? Decide(bool? reportsKeyReleases, TimeSpan waited) =>
        reportsKeyReleases ?? (waited >= Patience ? false : null);
}
