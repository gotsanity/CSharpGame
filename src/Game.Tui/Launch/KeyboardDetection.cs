using System.Diagnostics;
using Game.Tui.Input;
using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Game.Tui.Launch;

/// <summary>
/// Waits, with the UI loop running, for the terminal to answer Terminal.Gui's keyboard-protocol query, then
/// picks the movement mode (<see cref="MovementModeProbe"/>).
/// </summary>
internal static class KeyboardDetection
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan MessageDelay = TimeSpan.FromMilliseconds(150);

    /// <returns>True for chord mode, false for fallback mode.</returns>
    public static bool Chorded(IApplication app)
    {
        var waited = Stopwatch.StartNew();
        if (Decide() is { } immediate)
        {
            return immediate;
        }

        bool? decided = null;
        var closed = false;

        // A blank screen while waiting; the message only appears if the wait is noticeable, so a quick answer
        // does not flash a dialog.
        using var waiting = new Runnable { Width = Dim.Fill(), Height = Dim.Fill() };
        app.AddTimeout(PollInterval, () =>
        {
            if (closed)
            {
                return false;
            }

            decided = Decide();
            if (decided is null)
            {
                if (waited.Elapsed >= MessageDelay && waiting.SubViews.Count == 0)
                {
                    waiting.Add(new Label { Text = "Detecting keyboard…", X = Pos.Center(), Y = Pos.Center() });
                }

                return true;
            }

            app.RequestStop(waiting);
            return false;
        });
        app.Run(waiting);
        closed = true;

        // Closed early (Esc) without an answer: use what is known now.
        return decided ?? Decide() ?? false;

        bool? Decide() => MovementModeProbe.Decide(KeyMapping.ReportsKeyReleases(app.Driver), waited.Elapsed);
    }
}
