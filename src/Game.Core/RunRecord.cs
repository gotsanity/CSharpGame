namespace Game.Core;

/// <summary>
/// Everything needed to replay a run exactly (ADR-0003): the seed, every applied command with its tick stamp,
/// in the order it applied, and the tick the run had reached. Attach it to a bug report and
/// <see cref="Run.Replay"/> reproduces the run.
/// </summary>
public sealed record RunRecord(ulong Seed, ValueList<Command> Commands, long FinalTick);
