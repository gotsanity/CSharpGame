namespace Game.Core;

/// <summary>
/// Everything needed to replay a run exactly (ADR-0003), together with the content it was created from: the seed,
/// every applied command with its tick stamp, in the order it applied, the tick the run had reached, for a run on a
/// hand-built floor its setup, the fingerprint of its content, and the character the player played. Attach it to a bug report and
/// <see cref="Run.Replay(RunRecord, ContentCatalog?)"/> reproduces the run from it and content with that fingerprint.
/// </summary>
/// <param name="ContentFingerprint">
/// The fingerprint of the content the run was created from, or null for a run created without content.
/// </param>
/// <param name="Character">The created character the player played, or null for a run created without one.</param>
public sealed record RunRecord(
    ulong Seed,
    ValueList<Command> Commands,
    long FinalTick,
    RunSetup? Setup = null,
    ContentFingerprint? ContentFingerprint = null,
    Character? Character = null);
