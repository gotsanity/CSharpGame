using Game.Content;
using Game.Core;

namespace Game.Tests.Simulation;

/// <summary>
/// Creatures leave the world (the floor above's monsters when the player takes the stairs; later, the dead).
/// A command naming one that is no longer there is ignored with an event, never a crash, and still replays.
/// </summary>
public class MissingCreatureTests
{
    private const ulong Seed = 2026;
    private static readonly CreatureId Monster = new(2);
    private static readonly ContentCatalog Content = LoadStarterContent();

    [Fact]
    public void A_monster_command_queued_past_the_stairs_is_ignored_and_the_run_replays()
    {
        var run = RunAtTheStairs();
        var tick = run.Snapshot().Tick;
        run.Submit(new TakeStairsCommand(tick, run.PlayerId));
        run.Submit(new StopCommand(tick + 5, Monster));

        run.Advance(10);

        Assert.Equal(new CommandIgnored(tick + 5, Monster, IgnoredBecause.CreatureGone), run.Events[^1]);
        AssertReplays(run);
    }

    [Fact]
    public void A_monster_command_in_the_same_tick_after_taking_the_stairs_is_ignored()
    {
        var run = RunAtTheStairs();
        var tick = run.Snapshot().Tick;
        run.Submit(new TakeStairsCommand(tick, run.PlayerId));
        run.Submit(new MoveCommand(tick, Monster, Direction.East));

        run.Advance(1);

        Assert.IsType<CreatureDescended>(run.Events[^2]);
        Assert.Equal(new CommandIgnored(tick, Monster, IgnoredBecause.CreatureGone), run.Events[^1]);
        AssertReplays(run);
    }

    [Fact]
    public void A_command_for_a_creature_already_gone_is_accepted_ignored_and_replayed_from_its_record()
    {
        var run = RunAtTheStairs();
        run.Submit(new TakeStairsCommand(run.Snapshot().Tick, run.PlayerId));
        run.Advance(5);

        // #2 was issued but has been left on floor 1: the command is well formed, so it is accepted.
        var tick = run.Snapshot().Tick;
        run.Submit(new MoveCommand(tick, Monster, Direction.North));
        run.Advance(5);

        Assert.Contains(new CommandIgnored(tick, Monster, IgnoredBecause.CreatureGone), run.Events);
        AssertReplays(run);
    }

    [Fact]
    public void A_creature_id_never_issued_is_still_rejected_on_submit()
    {
        var run = RunAtTheStairs();
        run.Submit(new TakeStairsCommand(run.Snapshot().Tick, run.PlayerId));
        run.Advance(1);

        Assert.Throws<ArgumentException>(() => run.Submit(new StopCommand(run.Snapshot().Tick, new CreatureId(3))));
    }

    private static Run RunAtTheStairs()
    {
        var run = Run.Create(Seed, setup: null, Content);
        Assert.Contains(run.Snapshot().Creatures, c => c.Id == Monster);
        Walker.WalkTo(run, run.Snapshot().Stairs!.Value);
        return run;
    }

    private static void AssertReplays(Run run)
    {
        var replay = Run.Replay(run.Record(), Content);
        Assert.Equal(run.Snapshot(), replay.Snapshot());
        Assert.Equal(run.Events, replay.Events);
    }

    private static ContentCatalog LoadStarterContent()
    {
        var result = StarterContent.Load();
        Assert.True(result.Succeeded, result.Describe());
        return result.Content!;
    }
}
