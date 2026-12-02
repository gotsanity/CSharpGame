using System.Globalization;

namespace Game.Tui.Launch;

/// <summary>Reads a seed as the player types it: plain digits, the same in every culture.</summary>
internal static class SeedText
{
    public static bool TryParse(string? text, out ulong seed) =>
        ulong.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out seed);
}
