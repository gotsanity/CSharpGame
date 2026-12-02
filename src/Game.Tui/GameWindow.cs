using Game.Core;
using Game.Tui.Input;
using Terminal.Gui.App;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Game.Tui;

/// <summary>
/// The play screen. Drives the run from real time, feeds it translated keys, and redraws from snapshots.
/// </summary>
internal sealed class GameWindow : Window
{
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(25);

    private readonly IApplication _app;
    private readonly Run _run;
    private readonly InputTranslator _input;
    private readonly RealTimeClock _clock = new();
    private readonly MapView _map;
    private readonly Label _status;
    private readonly object? _frameTimer;

    public GameWindow(IApplication app, Run run)
    {
        _app = app;
        _run = run;
        _input = new InputTranslator(run.PlayerId);
        Title = "CSharpGame";

        var snapshot = run.Snapshot();
        _map = new MapView(snapshot) { X = 0, Y = 0, Width = Dim.Fill(), Height = Dim.Fill(1) };
        _status = new Label { X = 0, Y = Pos.AnchorEnd(1), Width = Dim.Fill(), Text = StatusText(snapshot) };
        Add(_map, _status);

        app.Keyboard.KeyDown += OnKey;
        app.Keyboard.KeyUp += OnKey;
        _frameTimer = app.AddTimeout(FrameInterval, OnFrame);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _app.Keyboard.KeyDown -= OnKey;
            _app.Keyboard.KeyUp -= OnKey;
            if (_frameTimer is not null)
            {
                _app.RemoveTimeout(_frameTimer);
            }
        }

        base.Dispose(disposing);
    }

    private void OnKey(object? sender, Key key)
    {
        if (KeyMapping.ToKeyInput(key) is not { } input)
        {
            return;
        }

        var commands = _input.Translate(input, _run.Snapshot().Tick);
        foreach (var command in commands)
        {
            _run.Submit(command);
        }

        key.Handled = commands.Count > 0;
    }

    private bool OnFrame()
    {
        var before = _run.Snapshot();
        for (var tick = before.Tick; tick < _clock.TicksElapsed; tick++)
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
        }

        return true;
    }

    private static string StatusText(RunSnapshot snapshot)
    {
        var seconds = snapshot.WorldTick / Run.TicksPerSecond;
        var state = snapshot.Paused ? "PAUSED" : "      ";
        return $" Seed {snapshot.Seed} │ {seconds / 60:00}:{seconds % 60:00} │ {state} │ WASD move · QEZC diagonals · Space pause · Esc quit";
    }
}
