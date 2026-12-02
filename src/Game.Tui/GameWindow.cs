using Game.Core;
using Game.Tui.Input;
using Game.Tui.Prose;
using Game.Tui.Timing;
using Terminal.Gui.App;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using KeyBindings = Game.Tui.Input.KeyBindings;

namespace Game.Tui;

/// <summary>
/// The play screen. Drives the run from real time, feeds it translated keys, and redraws from snapshots.
/// </summary>
internal sealed class GameWindow : Window
{
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(25);
    private const int ProseHeight = 4;
    private const int LogHeight = 5;
    private const int CooldownBarWidth = 10;

    private readonly IApplication _app;
    private readonly Run _run;
    private const int FlashTicks = 5 * Run.TicksPerSecond;

    private readonly InputTranslator _input;
    private readonly KeyBindings _bindings;
    private string _keyHelp;
    private string? _flash;
    private long _flashUntilTick;
    private readonly RealTimeClock _clock = new();
    private readonly TickPacer _pacer = new();
    private readonly MapView _map;
    private readonly Label _prose;
    private readonly Label _status;
    private readonly CombatLogView _log;
    private readonly object? _frameTimer;
    private int _eventCursor;
    private bool _deathShown;

    public GameWindow(IApplication app, Run run, KeyBindings bindings, bool chorded)
    {
        _app = app;
        _run = run;
        _input = new InputTranslator(run.PlayerId, chorded, bindings);
        _bindings = bindings;
        _keyHelp = bindings.HelpText(chorded);
        Title = "CSharpGame";

        var snapshot = run.Snapshot();
        _prose = new Label { X = 0, Y = 0, Width = Dim.Fill(), Height = ProseHeight, Text = SightProse.Describe(snapshot) };
        _prose.TextFormatter.WordWrap = true;
        _map = new MapView(snapshot) { X = 0, Y = Pos.Bottom(_prose), Width = Dim.Fill(), Height = Dim.Fill(LogHeight + 1) };
        _log = new CombatLogView { X = 0, Y = Pos.AnchorEnd(LogHeight + 1), Width = Dim.Fill(), Height = LogHeight };
        _status = new Label { X = 0, Y = Pos.AnchorEnd(1), Width = Dim.Fill(), Text = StatusText(snapshot) };
        Add(_prose, _map, _log, _status);

        app.Keyboard.KeyDown += OnKeyDown;
        app.Keyboard.KeyUp += OnKeyUp;
        HasFocusChanged += (_, e) =>
        {
            if (!e.NewValue)
            {
                ReleaseHeldKeys();
            }
        };
        IsModalChanged += (_, e) =>
        {
            if (!e.Value)
            {
                ReleaseHeldKeys();
            }
        };
        _frameTimer = app.AddTimeout(FrameInterval, OnFrame);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _app.Keyboard.KeyDown -= OnKeyDown;
            _app.Keyboard.KeyUp -= OnKeyUp;
            if (_frameTimer is not null)
            {
                _app.RemoveTimeout(_frameTimer);
            }
        }

        base.Dispose(disposing);
    }

    private void OnKeyDown(object? sender, Key key) => OnKey(key, released: false);

    // A driver may leave a key-up event's EventType at Press; it is a release all the same.
    private void OnKeyUp(object? sender, Key key) => OnKey(key, released: true);

    private void OnKey(Key key, bool released)
    {
        if (KeyMapping.ToKeyInput(key, released) is not { } input)
        {
            return;
        }

        // Keyboard events are app-wide; while a dialog is over the game, its keys are not the game's.
        if (_app.TopRunnableView != this)
        {
            return;
        }

        var wasChorded = _input.Chorded;
        var translation = _input.Translate(input, _run.Snapshot().Tick);
        Submit(translation.Commands);
        if (_input.Chorded != wasChorded)
        {
            // The driver delivered a key release after all: say so, and show the chord-mode help from now on.
            _keyHelp = _bindings.HelpText(chorded: true);
            Flash("Key releases detected: chorded movement is on.");
        }

        key.Handled = translation.Bound;
    }

    /// <summary>Key releases can go missing while the game is not receiving keys; stop rather than run on.</summary>
    private void ReleaseHeldKeys() => Submit(_input.ReleaseAll(_run.Snapshot().Tick));

    private void Submit(IReadOnlyList<Game.Core.Command> commands)
    {
        foreach (var command in commands)
        {
            _run.Submit(command);
        }
    }

    private void Flash(string message)
    {
        _flash = message;
        _flashUntilTick = _run.Snapshot().Tick + FlashTicks;
        _status.Text = StatusText(_run.Snapshot());
    }

    private bool OnFrame()
    {
        var before = _run.Snapshot();
        var plan = _pacer.Plan(_clock.TicksElapsed, before.Tick);
        if (plan.Stalled)
        {
            // Too far behind real time to catch up fairly: drop the gap and pause instead (ADR-0001).
            _run.Submit(new PauseCommand(before.Tick));
        }

        // Keys are translated as they arrive, stamped with the run's current tick; the translator's per-tick
        // Update runs here, just before each tick is processed. A key press always holds its move past its own
        // tick, so a key and an Update for the same tick give the same result in either order.
        for (var tick = before.Tick; tick < before.Tick + plan.TicksToAdvance; tick++)
        {
            foreach (var command in _input.Update(tick))
            {
                _run.Submit(command);
            }

            _run.Advance(1);
        }

        var after = _run.Snapshot();
        if (after != before)
        {
            _map.Show(after);
            _status.Text = StatusText(after);
            var prose = SightProse.Describe(after);
            if (prose != _prose.Text)
            {
                _prose.Text = prose;
            }
        }

        if (LogNewEvents(after) is { } ended && !_deathShown)
        {
            _deathShown = true;
            ShowDeathScreen(after, ended);
            return false;
        }

        return true;
    }

    /// <summary>Adds a log line for every new event worth telling. Returns the run's end, if it ended.</summary>
    private RunEnded? LogNewEvents(RunSnapshot snapshot)
    {
        var events = _run.EventsSince(_eventCursor);
        _eventCursor += events.Count;
        RunEnded? ended = null;
        foreach (var gameEvent in events)
        {
            if (CombatProse.For(gameEvent, snapshot) is { } line)
            {
                _log.Add(line);
            }

            ended ??= gameEvent as RunEnded;
        }

        return ended;
    }

    /// <summary>The basic death screen: who killed the player, and the seed to share. Closing it ends the game.</summary>
    private void ShowDeathScreen(RunSnapshot snapshot, RunEnded ended)
    {
        using var dialog = new Dialog { Title = "You have died" };
        dialog.Add(new Label { Text = CombatProse.DeathSummary(snapshot, ended), X = 1, Y = 1 });
        dialog.AddButton(new Button { Text = "Quit" });
        _app.Run(dialog);
        _app.RequestStop(this);
    }

    /// <summary>A flashed message while it lasts, otherwise the key help.</summary>
    private string Hint(long tick) => _flash is { } flash && tick < _flashUntilTick ? flash : $"{_keyHelp} · Esc quit";

    private string StatusText(RunSnapshot snapshot)
    {
        var seconds = snapshot.WorldTick / Run.TicksPerSecond;
        var state = snapshot.Paused ? "PAUSED" : "      ";
        var torchSeconds = WholeSeconds(snapshot.Player.TorchTicksLeft);
        var torch = torchSeconds > 0 ? $"Torch {torchSeconds / 60:00}:{torchSeconds % 60:00}" : "No light   ";
        var player = snapshot.Player;
        var action = player.ActionCooldownTicks == 0 ? "ready" : $"{WholeSeconds(player.ActionCooldownTicks)}s   ";
        var bonus = player.BonusActionCooldownTicks == 0 ? "ready" : $"{WholeSeconds(player.BonusActionCooldownTicks)}s   ";
        var target = snapshot.Target?.Name ?? "none";
        var combat = $"HP {player.HitPoints}/{player.MaxHitPoints} │ Action {CombatProse.CooldownBar(player.ActionCooldownTicks, CooldownBarWidth)} {action} │ Bonus {CombatProse.CooldownBar(player.BonusActionCooldownTicks, CooldownBarWidth)} {bonus} │ Target {target} ({_bindings.KeyNames(KeyAction.CycleTarget)}, 1 attack)";
        return $" {combat} │ Seed {snapshot.Seed} │ Floor {snapshot.FloorNumber}/{Floors.Count} │ {seconds / 60:00}:{seconds % 60:00} │ {torch} │ {state} │ {Hint(snapshot.Tick)}";
    }

    /// <summary>Ticks as whole seconds, rounded up, so a countdown shows 1 until it is really over.</summary>
    private static long WholeSeconds(long ticks) => (ticks + Run.TicksPerSecond - 1) / Run.TicksPerSecond;
}
