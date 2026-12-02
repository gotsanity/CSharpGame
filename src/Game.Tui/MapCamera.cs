namespace Game.Tui;

/// <summary>Which part of the map the map view shows, one axis at a time.</summary>
public static class MapCamera
{
    /// <summary>
    /// The map coordinate drawn at the view's first column (or row). A map that fits is centred; a larger one
    /// scrolls to keep <paramref name="focus"/> (the player) in the middle, but never past the map's edges.
    /// </summary>
    public static int Origin(int mapLength, int viewportLength, int focus)
    {
        if (mapLength <= viewportLength)
        {
            return -((viewportLength - mapLength) / 2);
        }

        return Math.Clamp(focus - viewportLength / 2, 0, mapLength - viewportLength);
    }
}
