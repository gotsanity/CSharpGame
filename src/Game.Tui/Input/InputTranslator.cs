using Game.Core;

namespace Game.Tui.Input;

/// <summary>
/// Turns key events into tick-stamped simulation commands, in one of two movement modes.
/// </summary>
/// <remarks>
/// <para>
/// <b>Chord mode</b> (terminals that report key releases): the translator keeps the set of held movement keys,
/// and their directions add up to the heading, so W+D moves northeast and W+S cancel. A move command is sent
/// whenever the sum changes, and a stop once it comes to nothing. Repeats change nothing.
/// </para>
/// <para>
/// <b>Fallback mode</b> (no key releases): W/A/S/D move in the four main directions and Q/E/Z/C diagonally. A
/// held key is indistinguishable from repeated presses, so a move is held while presses keep arriving and
/// stopped once they have been quiet for <see cref="FallbackHoldTicks"/>; Space presses within
/// <see cref="PauseRepeatTicks"/> of the last are taken as key repeat.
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
    private readonly HashSet<Direction> _held = [];
    private Direction? _chordHeading;
    private long? _moveHeldUntil;
    private long? _lastPausePress;

    /// <param name="player">The creature that movement keys move.</param>
    /// <param name="terminalReportsKeyReleases">
    /// Whether the terminal reports key releases and repeats: true selects chord mode, false fallback mode.
    /// </param>
    public InputTranslator(CreatureId player, bool terminalReportsKeyReleases)
    {
        _player = player;
        _terminalReportsKeyReleases = terminalReportsKeyReleases;
    }

    /// <summary>Whether held keys chord into diagonals (true) or the fallback layout is in use (false).</summary>
    public bool Chorded => _terminalReportsKeyReleases;

    public Translation Translate(KeyInput input, long tick)
    {
        if (input.Key == FallbackKeys.Pause)
        {
            return input.Transition == KeyTransition.Up ? Translation.None : TranslatePause(input.Transition, tick);
        }

        if (FallbackKeys.DirectionFor(input.Key) is not { } direction)
        {
            return Translation.None;
        }

        return _terminalReportsKeyReleases ? TranslateChord(direction, input.Transition, tick) : TranslateFallbackMove(direction, input.Transition, tick);
    }

    /// <summary>
    /// Call once per tick, just before that tick is processed; in fallback mode, releases a move whose key has
    /// gone quiet. Keys stamped with the same tick may be translated before or after this call: a press always
    /// holds its move past its own tick, so the order makes no difference.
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

    private Translation TranslateFallbackMove(Direction direction, KeyTransition transition, long tick)
    {
        if (transition == KeyTransition.Up)
        {
            return Translation.None;
        }

        _moveHeldUntil = tick + FallbackHoldTicks;
        return Translation.Of(new MoveCommand(tick, _player, direction));
    }

    private Translation TranslateChord(Direction direction, KeyTransition transition, long tick)
    {
        var changed = transition == KeyTransition.Up ? _held.Remove(direction) : _held.Add(direction);
        if (!changed)
        {
            return Translation.None;
        }

        var heading = Sum(_held);
        if (heading == _chordHeading)
        {
            return Translation.None;
        }

        _chordHeading = heading;
        return Translation.Of(heading is { } d ? new MoveCommand(tick, _player, d) : new StopCommand(tick, _player));
    }

    /// <summary>The direction the held directions add up to, or null if they cancel out.</summary>
    private static Direction? Sum(IEnumerable<Direction> held)
    {
        int dx = 0, dy = 0;
        foreach (var direction in held)
        {
            var (x, y) = direction.Offset();
            dx += x;
            dy += y;
        }

        var offset = (Math.Sign(dx), Math.Sign(dy));
        foreach (var direction in Enum.GetValues<Direction>())
        {
            if (direction.Offset() == offset)
            {
                return direction;
            }
        }

        return null;
    }

    private Translation TranslatePause(KeyTransition transition, long tick)
    {
        if (transition == KeyTransition.Repeat)
        {
            return Translation.None;
        }

        if (_terminalReportsKeyReleases)
        {
            return Translation.Of(new TogglePauseCommand(tick));
        }

        var isRepeat = tick - _lastPausePress < PauseRepeatTicks;
        _lastPausePress = tick;
        return isRepeat ? Translation.None : Translation.Of(new TogglePauseCommand(tick));
    }
}
