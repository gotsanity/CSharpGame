using Game.Core;

namespace Game.Tui.Input;

/// <summary>
/// Turns key events into tick-stamped simulation commands.
/// </summary>
/// <remarks>
/// W/A/S/D move in the four main directions and Q/E/Z/C diagonally; Space pauses. A move is held while
/// presses (or repeats) keep arriving and stopped once they have been quiet for <see cref="FallbackHoldTicks"/>.
/// <para>
/// In fallback mode the terminal reports no key releases, so a held key is indistinguishable from repeated
/// presses; Space presses within <see cref="PauseRepeatTicks"/> of the last are therefore taken as key repeat.
/// Terminals that report releases also flag repeats, so there every fresh Space press toggles pause and a quick
/// pause-unpause works. Chorded movement for those terminals, and rebinding, come later (issue #3).
/// </para>
/// </remarks>
public sealed class InputTranslator
{
    /// <summary>
    /// How long a move stays held after its last press. Longer than a typical OS key-repeat delay
    /// (about 0.5 s), so holding a key never stutters, yet short enough that a tap is a single step.
    /// </summary>
    public const int FallbackHoldTicks = 6;

    /// <summary>In fallback mode, Space presses closer together than this are key repeat, not new presses.</summary>
    public const int PauseRepeatTicks = 6;

    private readonly CreatureId _player;
    private readonly bool _terminalReportsKeyReleases;
    private long? _moveHeldUntil;
    private long? _lastPausePress;

    /// <param name="player">The creature that movement keys move.</param>
    /// <param name="terminalReportsKeyReleases">
    /// Whether the terminal reports key releases and repeats; false selects fallback mode.
    /// </param>
    public InputTranslator(CreatureId player, bool terminalReportsKeyReleases)
    {
        _player = player;
        _terminalReportsKeyReleases = terminalReportsKeyReleases;
    }

    public IReadOnlyList<Command> Translate(KeyInput input, long tick)
    {
        if (input.Transition == KeyTransition.Up)
        {
            return [];
        }

        if (input.Key == ' ')
        {
            return TranslatePause(input.Transition, tick);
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

    private IReadOnlyList<Command> TranslatePause(KeyTransition transition, long tick)
    {
        if (transition == KeyTransition.Repeat)
        {
            return [];
        }

        if (_terminalReportsKeyReleases)
        {
            return [new TogglePauseCommand(tick)];
        }

        var isRepeat = tick - _lastPausePress < PauseRepeatTicks;
        _lastPausePress = tick;
        return isRepeat ? [] : [new TogglePauseCommand(tick)];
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
