using System.Collections.Concurrent;
using Game.Core;

namespace Game.Tests.Simulation;

/// <summary>Deterministic seed picking for tests that need a particular room layout.</summary>
internal static class Seeds
{
    // Generating a floor per candidate seed adds up, and tests ask for the same few layouts again and again.
    private static readonly ConcurrentDictionary<(Direction, int), ulong> Found = new();

    /// <summary>
    /// The lowest seed whose player starts with at least <paramref name="tiles"/> floor tiles ahead in
    /// <paramref name="direction"/>. The search is a pure function of its arguments, so it always
    /// yields the same fixed seed.
    /// </summary>
    public static ulong WithRoomToWalk(Direction direction, int tiles) =>
        Found.GetOrAdd((direction, tiles), key => Search(key.Item1, key.Item2));

    private static ulong Search(Direction direction, int tiles)
    {
        for (ulong seed = 0; seed < 10_000; seed++)
        {
            var snapshot = Run.Create(seed).Snapshot();
            var position = snapshot.Player.Position;
            var clear = true;
            for (var i = 0; i < tiles && clear; i++)
            {
                position = position.Step(direction);
                clear = snapshot.Map[position] == Tile.Floor;
            }

            if (clear)
            {
                return seed;
            }
        }

        throw new InvalidOperationException($"No seed gives {tiles} tiles of room heading {direction}.");
    }
}
