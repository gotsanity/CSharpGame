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
/// <see cref="ActionRepeatTicks"/> of its last press are taken as key repeat. The first key release or flagged
/// repeat proves the terminal reports them after all, and switches the translator to chord mode for good.
/// </para>
/// <para>
/// Every other bound key acts once per press, in both modes: Space toggles pause, I and F open the inventory and
/// cast menus, and the rest send their action commands. Which key does what comes from <see cref="KeyBindings"/>;
/// the keys 1 to 9 are always the <see cref="QuickBar"/>'s.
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
    private readonly KeyBindings _bindings;
    private readonly QuickBar _quickBar;
    private readonly Dictionary<KeyAction, long> _lastActionPress = [];
    private readonly Dictionary<int, long> _lastSlotPress = [];
    private readonly HashSet<Direction> _held = [];
    private readonly HashSet<char> _down = [];
    private Direction? _chordHeading;
    private Direction? _fallbackHeading;
    private long? _moveHeldUntil;

    /// <param name="player">The creature that movement keys move.</param>
    /// <param name="chorded">Whether to start in chord mode (the terminal reports key releases) or fallback mode.</param>
    /// <param name="bindings">Which key does what; <see cref="KeyBindings.Default"/> if omitted.</param>
    /// <param name="quickBar">What the quick bar keys 1 to 9 do; <see cref="QuickBar.Default"/> if omitted.</param>
    public InputTranslator(CreatureId player, bool chorded, KeyBindings? bindings = null, QuickBar? quickBar = null)
    {
        _player = player;
        Chorded = chorded;
        _bindings = bindings ?? KeyBindings.Default;
        _quickBar = quickBar ?? QuickBar.Default;
    }

    /// <summary>Whether held keys chord into diagonals. Starts as given; turns true if a key release arrives.</summary>
    public bool Chorded { get; private set; }

    public Translation Translate(KeyInput input, long tick)
    {
        if (!Chorded && input.Transition != KeyTransition.Down)
        {
            SwitchToChords();
        }

        if (Chorded)
        {
            // Some drivers report releases but send autorepeat as fresh presses: a press of a key that is already
            // down is a repeat.
            var key = char.ToUpperInvariant(input.Key);
            if (input.Transition == KeyTransition.Up)
            {
                _down.Remove(key);
            }
            else if (!_down.Add(key))
            {
                input = input with { Transition = KeyTransition.Repeat };
            }
        }

        return TranslateKey(input, tick);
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

        return ReleaseFallbackMove(tick);
    }

    /// <summary>
    /// Forgets every held key and stops any move they were making. Call when key releases may go missing: when
    /// the game loses focus or a modal screen opens over it.
    /// </summary>
    public IReadOnlyList<Command> ReleaseAll(long tick)
    {
        _held.Clear();
        _down.Clear();
        if (!Chorded)
        {
            return _moveHeldUntil is null ? [] : ReleaseFallbackMove(tick);
        }

        return Settle(tick) is { } stop ? [stop] : [];
    }

    private Translation TranslateKey(KeyInput input, long tick)
    {
        if (QuickBar.SlotFor(input.Key) is { } slot)
        {
            return IsFreshPress(_lastSlotPress, slot, input.Transition, tick) && _quickBar.CommandFor(slot, _player, tick) is { } command
                ? Translation.Of(command)
                : Translation.Nothing;
        }

        if (_bindings.ActionFor(input.Key) is not { } action)
        {
            return Translation.Unbound;
        }

        if (action.Direction() is { } direction)
        {
            return Chorded
                ? TranslateChord(direction, input.Transition, tick)
                : TranslateFallbackMove(direction, input.Transition, tick);
        }

        return IsFreshPress(_lastActionPress, action, input.Transition, tick) ? Act(action, tick) : Translation.Nothing;
    }

    /// <summary>
    /// Enters chord mode. A move still held from fallback mode carries over as a held key, so its own release
    /// (or a key that changes the heading) ends it, and a release of a key never seen going down does not.
    /// </summary>
    private void SwitchToChords()
    {
        Chorded = true;
        if (_moveHeldUntil is not null && _fallbackHeading is { } heading)
        {
            _held.Add(heading);
            _down.Add(_bindings.KeyFor(ToMoveAction(heading)));
            _chordHeading = heading;
        }

        _moveHeldUntil = null;
        _fallbackHeading = null;
    }

    private static KeyAction ToMoveAction(Direction direction) =>
        Enum.GetValues<KeyAction>().First(action => action.Direction() == direction);

    private Translation TranslateFallbackMove(Direction direction, KeyTransition transition, long tick)
    {
        if (transition == KeyTransition.Up)
        {
            return Translation.Nothing;
        }

        _moveHeldUntil = tick + FallbackHoldTicks;
        _fallbackHeading = direction;
        return Translation.Of(new MoveCommand(tick, _player, direction));
    }

    private IReadOnlyList<Command> ReleaseFallbackMove(long tick)
    {
        _moveHeldUntil = null;
        _fallbackHeading = null;
        return [new StopCommand(tick, _player)];
    }

    private Translation TranslateChord(Direction direction, KeyTransition transition, long tick)
    {
        if (transition == KeyTransition.Up)
        {
            _held.Remove(direction);
        }
        else
        {
            _held.Add(direction);
        }

        return Settle(tick) is { } command ? Translation.Of(command) : Translation.Nothing;
    }

    /// <summary>Brings the chord heading in line with the held keys; the command that does so, if any.</summary>
    private Command? Settle(long tick)
    {
        var heading = Sum(_held);
        if (heading == _chordHeading)
        {
            return null;
        }

        _chordHeading = heading;
        return heading is { } d ? new MoveCommand(tick, _player, d) : new StopCommand(tick, _player);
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
    /// <param name="lastPress">When each action (or quick bar slot) was last pressed, for fallback mode's repeat detection.</param>
    private bool IsFreshPress<TKey>(Dictionary<TKey, long> lastPress, TKey action, KeyTransition transition, long tick)
        where TKey : notnull
    {
        if (transition != KeyTransition.Down)
        {
            return false;
        }

        if (Chorded)
        {
            return true;
        }

        var isRepeat = lastPress.TryGetValue(action, out var last) && tick - last < ActionRepeatTicks;
        lastPress[action] = tick;
        return !isRepeat;
    }

    /// <summary>Where the player is heading, if anywhere: the direction a door key aims at.</summary>
    private Direction? Heading => Chorded ? _chordHeading : _fallbackHeading;

    private Translation Act(KeyAction action, long tick) => action switch
    {
        KeyAction.Pause => Translation.Of(new TogglePauseCommand(tick)),
        KeyAction.Inventory => Translation.Open(Menu.Inventory),
        KeyAction.Cast => Translation.Open(Menu.Cast),
        KeyAction.PickUp => Translation.Of(new PickUpCommand(tick, _player)),
        KeyAction.OpenClose => Translation.Of(new OpenCloseCommand(tick, _player, Heading)),
        KeyAction.Hide => Translation.Of(new HideCommand(tick, _player)),
        KeyAction.Search => Translation.Of(new SearchCommand(tick, _player)),
        KeyAction.Rest => Translation.Of(new RestCommand(tick, _player, RestKind.Short)),
        KeyAction.Stairs => Translation.Of(new TakeStairsCommand(tick, _player)),
        KeyAction.CycleTarget => Translation.Of(new CycleTargetCommand(tick, _player)),
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Not a single-key action."),
    };
}
