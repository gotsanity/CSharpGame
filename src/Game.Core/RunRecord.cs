namespace Game.Core;

/// <summary>
/// Everything needed to replay a run exactly (ADR-0003): the seed, every applied command with its tick stamp,
/// in the order it applied, the tick the run had reached and, for a run on a hand-built floor, its setup. Attach it to a bug report and
/// <see cref="Run.Replay"/> reproduces the run.
/// </summary>
public sealed record RunRecord(ulong Seed, ValueList<Command> Commands, long FinalTick, RunSetup? Setup = null);
