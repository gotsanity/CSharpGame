using Game.Core;

namespace Game.Tui.Input;

/// <summary>
/// Turns key events into tick-stamped simulation commands.
/// </summary>
/// <remarks>
/// Fallback mode, for terminals that do not report key releases: W/A/S/D move in the four main
/// directions and Q/E/Z/C diagonally; Space pauses. Without key-up events a held key looks like a stream
/// of repeated presses, so a move is held while presses keep arriving and stopped once they have been
/// quiet for <see cref="FallbackHoldTicks"/>. Chord mode and rebinding come later (issue #3).
/// </remarks>
public sealed class InputTranslator
{
    /// <summary>
    /// How long a move stays held after its last press. Longer than a typical OS key-repeat delay
    /// (about 0.5 s), so holding a key never stutters, yet short enough that a tap is a single step.
    /// </summary>
    public const int FallbackHoldTicks = 6;

    /// <summary>Space presses closer together than this are key repeat from holding Space, not new presses.</summary>
    public const int PauseRepeatTicks = 6;

    private readonly CreatureId _player;
    private long? _moveHeldUntil;

    /// <param name="player">The creature that movement keys move.</param>
    public InputTranslator(CreatureId player)
    {
        _player = player;
    }
    private long? _lastPausePress;

    public IReadOnlyList<Command> Translate(KeyInput input, long tick)
    {
        if (input.Transition != KeyTransition.Down)
        {
            return [];
        }

        if (input.Key == ' ')
        {
            var isRepeat = tick - _lastPausePress < PauseRepeatTicks;
            _lastPausePress = tick;
            return isRepeat ? [] : [new TogglePauseCommand(tick)];
        }

        if (FallbackDirection(input.Key) is { } direction)
        {
            _moveHeldUntil = tick + FallbackHoldTicks;
            return [new MoveCommand(tick, _player, direction)];
        }

        return [];
    }

    /// <summary>
    /// Call once per tick, just before that tick is processed; releases a move whose key has gone quiet.
    /// Keys stamped with the same tick may be translated before or after this call: a press always holds its
    /// move past its own tick, so the order makes no difference.
    /// </summary>
    public IReadOnlyList<Command> Update(long tick)
    {
        if (_moveHeldUntil is not { } heldUntil || tick < heldUntil)
        {
            return [];
        }

        _moveHeldUntil = null;
        return [new StopCommand(tick, _player)];
    }

    private static Direction? FallbackDirection(char key) => char.ToUpperInvariant(key) switch
    {
        'W' => Direction.North,
        'A' => Direction.West,
        'S' => Direction.South,
        'D' => Direction.East,
        'Q' => Direction.NorthWest,
        'E' => Direction.NorthEast,
        'Z' => Direction.SouthWest,
        'C' => Direction.SouthEast,
        _ => null,
    };
}
