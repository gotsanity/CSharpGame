using System.Diagnostics;
using Game.Core;

namespace Game.Tui;

/// <summary>
/// Converts elapsed real time into simulation ticks, so game time runs 1:1 with real time (ADR-0001).
/// Timer callbacks can arrive late or early; counting from a single start instant means the run
/// never drifts, it just catches up on the next frame.
/// </summary>
internal sealed class RealTimeClock
{
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

    /// <summary>How many ticks should have been processed by now.</summary>
    public long TicksElapsed => _stopwatch.ElapsedTicks * Run.TicksPerSecond / Stopwatch.Frequency;
}
