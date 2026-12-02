using System.Diagnostics;
using Game.Core;

namespace Game.Tui.Timing;

/// <summary>
/// Measures elapsed real time in simulation ticks (ADR-0001). Counting from a single start instant means
/// late or early timer callbacks never cause drift; <see cref="TickPacer"/> decides what to do with the result.
/// </summary>
internal sealed class RealTimeClock
{
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

    /// <summary>Whole ticks of real time since the clock started.</summary>
    public long TicksElapsed => _stopwatch.ElapsedTicks * Run.TicksPerSecond / Stopwatch.Frequency;
}
