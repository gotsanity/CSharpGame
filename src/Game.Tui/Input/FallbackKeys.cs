using Game.Core;

namespace Game.Tui.Input;

/// <param name="Key">The key, upper case; translation ignores case.</param>
/// <param name="Direction">The direction it moves.</param>
public readonly record struct MoveBinding(char Key, Direction Direction);

/// <summary>
/// The fallback key layout: the single source for both <see cref="InputTranslator"/> and the help text,
/// so the two cannot drift apart. Rebinding comes later (issue #3).
/// </summary>
public static class FallbackKeys
{
    public const char Pause = ' ';

    public static IReadOnlyList<MoveBinding> Orthogonal { get; } =
    [
        new('W', Direction.North),
        new('A', Direction.West),
        new('S', Direction.South),
        new('D', Direction.East),
    ];

    public static IReadOnlyList<MoveBinding> Diagonal { get; } =
    [
        new('Q', Direction.NorthWest),
        new('E', Direction.NorthEast),
        new('Z', Direction.SouthWest),
        new('C', Direction.SouthEast),
    ];

    public static IReadOnlyList<MoveBinding> Moves { get; } = [.. Orthogonal, .. Diagonal];

    public static string HelpText { get; } =
        $"{Keys(Orthogonal)} move · {Keys(Diagonal)} diagonals · Space pause";

    public static Direction? DirectionFor(char key)
    {
        var upper = char.ToUpperInvariant(key);
        foreach (var binding in Moves)
        {
            if (binding.Key == upper)
            {
                return binding.Direction;
            }
        }

        return null;
    }

    private static string Keys(IEnumerable<MoveBinding> bindings) => string.Join('/', bindings.Select(b => b.Key));
}
