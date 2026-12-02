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
/// stopped once they have been quiet for <see cref="FallbackHoldTicks"/>; presses of any other key within
/// <see cref="ActionRepeatTicks"/> of its last press are taken as key repeat.
/// </para>
/// <para>
/// Every other bound key acts once per press, in both modes: Space toggles pause, I and F open the inventory and
/// cast menus, and the rest send their action commands. Which key does what comes from <see cref="KeyBindings"/>.
/// </para>
/// </remarks>
public sealed class InputTranslator
{
    /// <summary>
    /// How long a move stays held after its last press. Longer than a typical OS key-repeat delay
    /// (about 0.5 s), so holding a key never stutters, yet short enough that a tap is a single step.
    /// </summary>
    public const int FallbackHoldTicks = 6;

    /// <summary>In fallback mode, presses of a non-movement key closer together than this are key repeat.</summary>
    public const int ActionRepeatTicks = 6;

    private readonly CreatureId _player;
    private readonly bool _terminalReportsKeyReleases;
    private readonly KeyBindings _bindings;
    private readonly Dictionary<KeyAction, long> _lastActionPress = [];
    private readonly HashSet<Direction> _held = [];
    private Direction? _chordHeading;
    private long? _moveHeldUntil;

    /// <param name="player">The creature that movement keys move.</param>
    /// <param name="terminalReportsKeyReleases">
    /// Whether the terminal reports key releases and repeats: true selects chord mode, false fallback mode.
    /// </param>
    /// <param name="bindings">Which key does what; <see cref="KeyBindings.Default"/> if omitted.</param>
    public InputTranslator(CreatureId player, bool terminalReportsKeyReleases, KeyBindings? bindings = null)
    {
        _player = player;
        _terminalReportsKeyReleases = terminalReportsKeyReleases;
        _bindings = bindings ?? KeyBindings.Default;
    }

    /// <summary>Whether held keys chord into diagonals (true) or the fallback layout is in use (false).</summary>
    public bool Chorded => _terminalReportsKeyReleases;

    public Translation Translate(KeyInput input, long tick)
    {
        if (_bindings.ActionFor(input.Key) is not { } action)
        {
            return Translation.None;
        }

        if (action.Direction() is { } direction)
        {
            return _terminalReportsKeyReleases
                ? TranslateChord(direction, input.Transition, tick)
                : TranslateFallbackMove(direction, input.Transition, tick);
        }

        return IsFreshPress(action, input.Transition, tick) ? Act(action, tick) : Translation.None;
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

    /// <summary>Whether a key event is a new press rather than a release or key repeat.</summary>
    private bool IsFreshPress(KeyAction action, KeyTransition transition, long tick)
    {
        if (transition != KeyTransition.Down)
        {
            return false;
        }

        if (_terminalReportsKeyReleases)
        {
            return true;
        }

        var isRepeat = _lastActionPress.TryGetValue(action, out var last) && tick - last < ActionRepeatTicks;
        _lastActionPress[action] = tick;
        return !isRepeat;
    }

    private Translation Act(KeyAction action, long tick) => action switch
    {
        KeyAction.Pause => Translation.Of(new TogglePauseCommand(tick)),
        KeyAction.Inventory => Translation.Open(Menu.Inventory),
        KeyAction.Cast => Translation.Open(Menu.Cast),
        KeyAction.PickUp => Translation.Of(new PickUpCommand(tick, _player)),
        KeyAction.OpenClose => Translation.Of(new OpenCloseCommand(tick, _player)),
        KeyAction.Hide => Translation.Of(new HideCommand(tick, _player)),
        KeyAction.Search => Translation.Of(new SearchCommand(tick, _player)),
        KeyAction.Rest => Translation.Of(new RestCommand(tick, _player)),
        KeyAction.Stairs => Translation.Of(new TakeStairsCommand(tick, _player)),
        KeyAction.CycleTarget => Translation.Of(new CycleTargetCommand(tick, _player)),
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Not a single-key action."),
    };
}
