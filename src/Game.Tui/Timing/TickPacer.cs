namespace Game.Tui.Timing;

/// <param name="TicksToAdvance">How many ticks to advance the run this frame.</param>
/// <param name="Stalled">The front end fell too far behind real time; the backlog was dropped and the world should be paused.</param>
public readonly record struct FramePlan(int TicksToAdvance, bool Stalled);

/// <summary>
/// Decides, each frame, how far to advance the run so game time keeps pace with real time (ADR-0001).
/// Pure: the caller supplies elapsed real time in ticks, so this is testable without a clock.
/// </summary>
/// <remarks>
/// Small lateness is caught up. A stall longer than <see cref="MaxCatchUpTicks"/> (the process was suspended,
/// a debugger broke in, the machine slept) is not: replaying a long gap at once would let the world act while
/// the player could not see it. Instead the backlog is dropped and the frame reports a stall, so the front end
/// pauses the world. Real time is then counted from where the run was left.
/// </remarks>
public sealed class TickPacer
{
    /// <summary>The most real time, in ticks, that is caught up rather than treated as a stall: one second.</summary>
    public const int MaxCatchUpTicks = Game.Core.Run.TicksPerSecond;

    private long _droppedTicks;

    public FramePlan Plan(long realTicksElapsed, long runTick)
    {
        var due = realTicksElapsed - _droppedTicks - runTick;
        if (due > MaxCatchUpTicks)
        {
            _droppedTicks += due;
            return new FramePlan(0, Stalled: true);
        }

        return new FramePlan((int)Math.Max(0, due), Stalled: false);
    }
}
