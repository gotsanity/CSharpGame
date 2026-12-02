using Game.Content;
using Game.Core;

namespace Game.Tests.Content;

/// <summary>The content files the game ships with, loaded the way the game loads them at startup.</summary>
public class StarterContentTests
{
    private static ContentCatalog Load()
    {
        var result = ContentLoader.LoadDirectory(StarterContent.Directory, BehaviorRegistry.Default);
        Assert.True(result.Succeeded, result.Describe());
        return result.Content!;
    }

    [Fact]
    public void The_starter_content_loads_without_errors_against_the_built_in_behavior_scripts()
    {
        Load();
    }

    [Fact]
    public void The_starter_content_has_several_weapons_several_armors_and_a_few_monsters()
    {
        var content = Load();

        Assert.True(content.Weapons.Count >= 3, $"only {content.Weapons.Count} weapons");
        Assert.True(content.Armor.Count >= 3, $"only {content.Armor.Count} armors");
        Assert.True(content.Monsters.Count >= 2, $"only {content.Monsters.Count} monsters");
    }

    [Fact]
    public void Starter_stat_blocks_match_the_SRD()
    {
        var content = Load();

        // Transcribed from SRD 5.2.1, p. 290 (Goblin Warrior) and p. 91 (Longsword), as an independent check on the data.
        var goblin = content.Monsters.Single(m => m.Id == "goblin-warrior");
        Assert.Equal(
            ("Goblin Warrior", 290, CreatureSize.Small, 15, 10, new Dice(3, 6, 0), 30, new AbilityScores(8, 15, 10, 10, 8, 8), "1/4", 50),
            (goblin.Name, goblin.SrdPage, goblin.Size, goblin.ArmorClass, goblin.HitPoints, goblin.HitDice, goblin.Speed.Walk, goblin.Abilities, goblin.ChallengeRating, goblin.ExperiencePoints));
        Assert.Equal(["nimble-escape"], goblin.Behaviors.Select(b => b.Name));
        Assert.All(content.Monsters, m => Assert.Equal(60, m.DarkvisionFeet));

        var longsword = content.Weapons.Single(w => w.Id == "longsword");
        Assert.Equal(
            new WeaponDefinition(
                "longsword", "Longsword", 91, WeaponCategory.Martial, WeaponRange.Melee, new Dice(1, 8, 0), DamageType.Slashing,
                WeaponProperties.Versatile, new Dice(1, 10, 0), null, WeaponMastery.Sap),
            longsword);
    }

    [Fact]
    public void Starter_monster_attacks_match_the_SRD()
    {
        var content = Load();

        // Transcribed independently from SRD 5.2.1: Goblin Warrior p. 290, Kobold Warrior p. 302, Skeleton pp. 325-326, Giant Rat p. 353.
        var shortbow = new RangeFeet(80, 320);
        var expected = new Dictionary<string, MonsterAttack[]>
        {
            ["goblin-warrior"] =
            [
                new("Scimitar", AttackKind.Melee, 4, 5, null, new Dice(1, 6, 2), DamageType.Slashing, new Dice(1, 4, 0)),
                new("Shortbow", AttackKind.Ranged, 4, 0, shortbow, new Dice(1, 6, 2), DamageType.Piercing, new Dice(1, 4, 0)),
            ],
            ["kobold-warrior"] =
            [
                new("Dagger", AttackKind.MeleeOrRanged, 4, 5, new RangeFeet(20, 60), new Dice(1, 4, 2), DamageType.Piercing, null),
            ],
            ["giant-rat"] =
            [
                new("Bite", AttackKind.Melee, 5, 5, null, new Dice(1, 4, 3), DamageType.Piercing, null),
            ],
            ["skeleton"] =
            [
                new("Shortsword", AttackKind.Melee, 5, 5, null, new Dice(1, 6, 3), DamageType.Piercing, null),
                new("Shortbow", AttackKind.Ranged, 5, 0, shortbow, new Dice(1, 6, 3), DamageType.Piercing, null),
            ],
        };

        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), content.Monsters.Select(m => m.Id));
        Assert.All(content.Monsters, m => Assert.Equal(expected[m.Id], m.Attacks));
    }
}
