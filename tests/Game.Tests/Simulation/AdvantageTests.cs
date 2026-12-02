using Game.Core;

namespace Game.Tests.Simulation;

/// <summary>
/// Advantage and Disadvantage, from the SRD's unseen attackers and targets: an attacker its target cannot see has
/// Advantage, an attacker that cannot see its target has Disadvantage, and both together cancel. In these unlit rooms
/// who sees whom comes down to darkvision.
/// </summary>
public class AdvantageTests
{
    private static readonly CreatureId Player = new(1);
    private static readonly CreatureSetup SeesInTheDark = Layouts.InTheDark with { DarkvisionFeet = 60 };

    private static readonly IEnumerable<ulong> Seeds = Enumerable.Range(0, 40).Select(i => (ulong)i);

    private static AttackResolved FirstAttack(ulong seed, CreatureSetup player, CreatureSetup monster, bool playerAttacks)
    {
        var run = Fighters.Create(seed, Layouts.Parse(player, monster, "#####", "#@c.#", "#####"));
        if (playerAttacks)
        {
            run.Submit(new AttackCommand(0, Player));
        }

        // The player's attack opens the fight at once; a monster that starts it waits out its initiative first.
        run.Advance(playerAttacks ? 1 : Run.TicksPerRound + 1);
        return run.EventsOf<AttackResolved>().First(a => a.Attacker == (playerAttacks ? Player : new CreatureId(2)));
    }

    [Fact]
    public void Attacking_a_target_that_cannot_see_you_rolls_two_d20s_and_keeps_the_higher()
    {
        // The player sees the dummy by darkvision; the dummy, without darkvision, cannot see the player.
        var attacks = Seeds.Select(s => FirstAttack(s, SeesInTheDark, Fighters.As(Fighters.Dummy), playerAttacks: true)).ToList();

        Assert.All(attacks, a =>
        {
            Assert.Equal(RollMode.Advantage, a.Roll.Mode);
            Assert.Equal(2, a.Roll.D20s.Count);
            Assert.Equal(a.Roll.D20s.Max(), a.Roll.D20);
        });
        Assert.Contains(attacks, a => a.Roll.D20s[0] != a.Roll.D20s[1]);
    }

    [Fact]
    public void Attacking_a_target_you_cannot_see_rolls_two_d20s_and_keeps_the_lower()
    {
        // The biter, without darkvision, hears the player next to it but cannot see them; the player sees it.
        var attacks = Seeds.Select(s => FirstAttack(s, SeesInTheDark, Fighters.As(Fighters.Biter), playerAttacks: false)).ToList();

        Assert.All(attacks, a =>
        {
            Assert.Equal(RollMode.Disadvantage, a.Roll.Mode);
            Assert.Equal(2, a.Roll.D20s.Count);
            Assert.Equal(a.Roll.D20s.Min(), a.Roll.D20);
        });
        Assert.Contains(attacks, a => a.Roll.D20s[0] != a.Roll.D20s[1]);
    }

    [Fact]
    public void Advantage_and_Disadvantage_together_cancel_to_a_single_d20()
    {
        // Neither can see the other: the biter is unseen (Advantage) and cannot see its target (Disadvantage).
        var attacks = Seeds.Select(s => FirstAttack(s, Layouts.InTheDark, Fighters.As(Fighters.Biter), playerAttacks: false)).ToList();

        Assert.All(attacks, a =>
        {
            Assert.Equal(RollMode.Normal, a.Roll.Mode);
            Assert.Equal([a.Roll.D20], a.Roll.D20s);
        });
    }

    [Fact]
    public void Extra_damage_if_the_attack_roll_had_Advantage_is_added_only_with_Advantage()
    {
        // A goblin-like scimitar: 1d6 + 2, plus 1d4 if the attack roll had Advantage. Only a creature with
        // darkvision attacking one without has it here.
        var scimitar = new MonsterAttack("Scimitar", AttackKind.Melee, 30, 5, null, new Dice(1, 6, 2), DamageType.Slashing, new Dice(1, 4, 0));
        var goblin = Fighters.Monster("goblin", armorClass: 15, hitPoints: 100, scimitar);

        var unseen = FirstAttack(Fighters.FirstSeed(s => FirstAttack(s, Layouts.InTheDark, Fighters.As(goblin, darkvisionFeet: 60), false).Outcome == AttackOutcome.Hit),
            Layouts.InTheDark, Fighters.As(goblin, darkvisionFeet: 60), playerAttacks: false);
        var seen = FirstAttack(Fighters.FirstSeed(s => FirstAttack(s, Layouts.WithTorch, Fighters.As(goblin), false).Outcome == AttackOutcome.Hit),
            Layouts.WithTorch, Fighters.As(goblin), playerAttacks: false);

        Assert.Equal(RollMode.Advantage, unseen.Roll.Mode);
        Assert.Equal([new Dice(1, 6, 2), new Dice(1, 4, 0)], unseen.Damage!.Dice);
        Assert.Equal(unseen.Damage.Rolls.Sum() + 2, unseen.Damage.Total);
        Assert.Equal(RollMode.Normal, seen.Roll.Mode);
        Assert.Equal([new Dice(1, 6, 2)], seen.Damage!.Dice);
    }

    [Fact]
    public void Creatures_that_see_each_other_roll_a_single_d20()
    {
        var attack = FirstAttack(1, Layouts.WithTorch, Fighters.As(Fighters.Dummy), playerAttacks: true);

        Assert.Equal(RollMode.Normal, attack.Roll.Mode);
        Assert.Single(attack.Roll.D20s);
    }
}
