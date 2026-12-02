using System.Security.Cryptography;

namespace Game.Tui.Launch;

/// <summary>Picks the seed for a new run when the player does not choose one.</summary>
internal static class RandomSeed
{
    /// <summary>
    /// A fresh seed for a new run. Kept to nine digits so it is easy to read out and share;
    /// typed seeds may use the full 64-bit range.
    /// </summary>
    public static ulong Next() => (ulong)RandomNumberGenerator.GetInt32(1_000_000_000);
}
