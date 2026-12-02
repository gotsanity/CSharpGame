using Game.Core;
using Game.Tests.Simulation;
using Game.Tui.Prose;

namespace Game.Tests.Prose;

/// <summary>The combat log's prose, with the roll in a separate (dimmed) suffix.</summary>
public class CombatProseTests
{
    private static readonly CreatureId You = new(1);
    private static readonly CreatureId Goblin = new(2);

    private static readonly MonsterDefinition GoblinWarrior = Fighters.Monster("goblin-warrior", 15, 10, null) with { Name = "Goblin Warrior" };

    /// <summary>The player and a goblin warrior side by side.</summary>
    private static RunSnapshot Snapshot() =>
        Fighters.Create(1, Layouts.Parse(Layouts.WithTorch, Fighters.As(GoblinWarrior), "#####", "#@c.#", "#####")).Snapshot();

    private static AttackResolved Attack(CreatureId attacker, CreatureId target, string weapon, int d20, int modifier, int ac, AttackOutcome outcome, int damage) =>
        new(7, attacker, target, weapon, new AttackRoll(RollMode.Normal, new ValueList<int>([d20]), d20, modifier), ac, outcome,
            outcome == AttackOutcome.Miss ? null : new DamageRoll(new ValueList<Dice>([new Dice(1, 8, 3)]), new ValueList<int>([damage - 3]), damage, DamageType.Slashing),
            10 - damage);

    [Fact]
    public void A_hit_by_the_player_reads_as_prose_with_the_roll_against_AC_after_it()
    {
        var line = CombatProse.For(Attack(You, Goblin, "Longsword", 12, 5, 15, AttackOutcome.Hit, 7), Snapshot());

        Assert.Equal(new LogLine("You hit the goblin warrior with your longsword for 7 slashing damage.", "(17 vs 15)", LogTone.DamageDealt), line);
    }

    [Fact]
    public void A_miss_by_the_player()
    {
        var line = CombatProse.For(Attack(You, Goblin, "Longsword", 4, 5, 15, AttackOutcome.Miss, 0), Snapshot());

        Assert.Equal(new LogLine("Your longsword misses the goblin warrior.", "(9 vs 15)", LogTone.Neutral), line);
    }

    [Fact]
    public void A_monster_hitting_and_missing_the_player()
    {
        var hit = CombatProse.For(Attack(Goblin, You, "Scimitar", 14, 4, 18, AttackOutcome.Hit, 5), Snapshot());
        var miss = CombatProse.For(Attack(Goblin, You, "Scimitar", 10, 4, 18, AttackOutcome.Miss, 0), Snapshot());

        Assert.Equal(new LogLine("The goblin warrior hits you with its scimitar for 5 slashing damage.", "(18 vs 18)", LogTone.DamageTaken), hit);
        Assert.Equal(new LogLine("The goblin warrior's scimitar misses you.", "(14 vs 18)", LogTone.Neutral), miss);
    }

    [Fact]
    public void A_critical_hit_says_so()
    {
        var line = CombatProse.For(Attack(Goblin, You, "Scimitar", 20, 4, 18, AttackOutcome.CriticalHit, 9), Snapshot());

        Assert.Equal(new LogLine("The goblin warrior lands a critical hit on you with its scimitar for 9 slashing damage!", "(natural 20)", LogTone.DamageTaken), line);
    }

    [Fact]
    public void A_natural_1_is_shown_as_such()
    {
        var line = CombatProse.For(Attack(Goblin, You, "Scimitar", 1, 30, 18, AttackOutcome.Miss, 0), Snapshot());

        Assert.Equal("(natural 1)", line!.Detail);
    }

    [Fact]
    public void Deaths_and_noticing_are_status_lines()
    {
        Assert.Equal(new LogLine("The goblin warrior dies.", null, LogTone.Status), CombatProse.For(new CreatureDied(3, Goblin, You), Snapshot()));
        Assert.Equal(new LogLine("You die.", null, LogTone.DamageTaken), CombatProse.For(new CreatureDied(3, You, Goblin), Snapshot()));
        Assert.Equal(new LogLine("The goblin warrior notices you!", null, LogTone.Status), CombatProse.For(new CreatureNoticed(3, Goblin, You), Snapshot()));
    }

    [Fact]
    public void A_rejected_attack_tells_the_player_why()
    {
        var snapshot = Snapshot();

        Assert.Equal(
            new LogLine("You are not ready to act again yet.", "(2.5 s)", LogTone.Neutral),
            CombatProse.For(new ActionRejected(3, You, ActionRejection.OnCooldown, 25), snapshot));
        Assert.Equal("There is nothing in sight to attack.", CombatProse.For(new ActionRejected(3, You, ActionRejection.NoTarget), snapshot)!.Text);
        Assert.Equal("The goblin warrior is out of reach.", CombatProse.For(new ActionRejected(3, You, ActionRejection.OutOfReach), snapshot)!.Text);
        Assert.Equal("The world is paused.", CombatProse.For(new ActionRejected(3, You, ActionRejection.Paused), snapshot)!.Text);
    }

    [Fact]
    public void Events_not_worth_telling_give_no_line()
    {
        Assert.Null(CombatProse.For(new CreatureMoved(3, You, new Position(1, 1), new Position(2, 1)), Snapshot()));
        Assert.Null(CombatProse.For(new CommandIgnored(3, Goblin, IgnoredBecause.CreatureGone), Snapshot()));
    }

    [Fact]
    public void Lines_from_the_existing_messages_are_kept()
    {
        Assert.Equal(new LogLine("There are no stairs down here.", null, LogTone.Neutral), CombatProse.For(new NoStairsHere(3, You, new Position(1, 1)), Snapshot()));
    }

    [Fact]
    public void The_death_summary_names_the_killer_and_shows_the_seed()
    {
        var snapshot = Snapshot();

        Assert.Equal(
            "You were killed by the goblin warrior on floor 1, 0:00 into the run.\n\nSeed 1",
            CombatProse.DeathSummary(snapshot, new RunEnded(3, You, Goblin)));
    }

    [Theory]
    [InlineData(0, "██████████")]
    [InlineData(60, "░░░░░░░░░░")]
    [InlineData(30, "█████░░░░░")]
    [InlineData(59, "░░░░░░░░░░")]
    [InlineData(1, "█████████░")]
    public void The_cooldown_bar_fills_as_the_action_comes_ready(int ticksLeft, string bar)
    {
        Assert.Equal(bar, CombatProse.CooldownBar(ticksLeft, width: 10));
    }
}
