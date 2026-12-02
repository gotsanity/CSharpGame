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

    [Fact]
    public void The_starter_content_has_the_four_classes_all_nine_species_the_four_backgrounds_and_the_origin_feats()
    {
        var content = Load();

        // SRD 5.2.1: Character Creation p. 20 names the nine species; p. 83 the four backgrounds; p. 87 the origin feats.
        Assert.Equal(["cleric", "fighter", "rogue", "wizard"], content.Classes.Select(c => c.Id));
        Assert.Equal(
            ["dragonborn", "dwarf", "elf", "gnome", "goliath", "halfling", "human", "orc", "tiefling"],
            content.Species.Select(s => s.Id));
        Assert.Equal(["acolyte", "criminal", "sage", "soldier"], content.Backgrounds.Select(b => b.Id));
        Assert.Equal(["alert", "magic-initiate", "savage-attacker", "skilled"], content.Feats.Select(f => f.Id));
        Assert.All(content.Feats, f => Assert.Equal((FeatCategory.Origin, 87), (f.Category, f.SrdPage)));
    }

    [Fact]
    public void Starter_classes_match_the_SRD_core_traits_tables()
    {
        var content = Load();

        // Transcribed from the Core Traits tables: Cleric p. 36, Fighter p. 47, Rogue p. 61, Wizard p. 77.
        Assert.Equal(
            [("cleric", 36, 8), ("fighter", 47, 10), ("rogue", 61, 8), ("wizard", 77, 6)],
            content.Classes.Select(c => (c.Id, c.SrdPage, c.HitDie)));
        var fighter = content.Classes.Single(c => c.Id == "fighter");
        Assert.Equal([Ability.Strength, Ability.Dexterity], fighter.PrimaryAbilities);
        Assert.Equal([Ability.Strength, Ability.Constitution], fighter.SavingThrows);
        Assert.Equal([ArmorCategory.Light, ArmorCategory.Medium, ArmorCategory.Heavy, ArmorCategory.Shield], fighter.ArmorTraining);
        Assert.Equal([EquipmentChoice.A, EquipmentChoice.B, EquipmentChoice.C], fighter.StartingEquipment.Select(o => o.Option));
        Assert.Equal(
            "Chain Mail, Greatsword, Flail, 8 Javelin, Dungeoneer's Pack, 4 GP",
            Describe(content, fighter.StartingEquipment[0]));
        Assert.Equal(
            "Studded Leather Armor, Scimitar, Shortsword, Longbow, 20 Arrows, Quiver, Dungeoneer's Pack, 11 GP",
            Describe(content, fighter.StartingEquipment[1]));
        Assert.Equal("155 GP", Describe(content, fighter.StartingEquipment[2]));

        var rogue = content.Classes.Single(c => c.Id == "rogue");
        Assert.Equal(4, rogue.Skills.Count);
        Assert.Equal(
            "Leather Armor, 2 Dagger, Shortsword, Shortbow, 20 Arrows, Quiver, Thieves' Tools, Burglar's Pack, 8 GP",
            Describe(content, rogue.StartingEquipment[0]));
        Assert.Equal("100 GP", Describe(content, rogue.StartingEquipment[1]));

        var cleric = content.Classes.Single(c => c.Id == "cleric");
        Assert.Equal("Chain Shirt, Shield, Mace, Holy Symbol, Priest's Pack, 7 GP", Describe(content, cleric.StartingEquipment[0]));
        Assert.Equal("110 GP", Describe(content, cleric.StartingEquipment[1]));

        var wizard = content.Classes.Single(c => c.Id == "wizard");
        Assert.Empty(wizard.ArmorTraining);
        Assert.Equal(
            "2 Dagger, Quarterstaff (arcane focus), Robe, Spellbook, Scholar's Pack, 5 GP", Describe(content, wizard.StartingEquipment[0]));
        Assert.Equal("55 GP", Describe(content, wizard.StartingEquipment[1]));
    }

    [Fact]
    public void Starter_species_match_the_SRD()
    {
        var content = Load();

        // Transcribed from "Species Descriptions", p. 84-86: page, speed, darkvision and sizes.
        Assert.Equal(
            [
                ("dragonborn", 84, 30, 60, "Medium"), ("dwarf", 84, 30, 120, "Medium"), ("elf", 84, 30, 60, "Medium"),
                ("gnome", 85, 30, 60, "Small"), ("goliath", 85, 35, 0, "Medium"), ("halfling", 86, 30, 0, "Small"),
                ("human", 86, 30, 0, "Medium/Small"), ("orc", 86, 30, 120, "Medium"), ("tiefling", 86, 30, 60, "Medium/Small"),
            ],
            content.Species.Select(s => (s.Id, s.SrdPage, s.SpeedFeet, s.DarkvisionFeet, string.Join("/", s.Sizes))));
        var elf = content.Species.Single(s => s.Id == "elf");
        Assert.Equal(120, elf.Choice!.Options.Single(o => o.Id == "drow").DarkvisionFeet);
        Assert.Equal(35, elf.Choice.Options.Single(o => o.Id == "wood-elf").SpeedFeet);
        Assert.Equal(1, content.Species.Single(s => s.Id == "dwarf").HitPointBonusPerLevel);
        Assert.Equal([DamageType.Poison], content.Species.Single(s => s.Id == "dwarf").Resistances);
        Assert.Equal(["human"], content.Species.Where(s => s.OriginFeat).Select(s => s.Id));
        Assert.Equal(10, content.Species.Single(s => s.Id == "dragonborn").Choice!.Options.Count);
        Assert.Equal(DamageType.Fire, content.Species.Single(s => s.Id == "tiefling").Choice!.Options.Single(o => o.Id == "infernal").Resistance);
    }

    [Fact]
    public void Starter_backgrounds_match_the_SRD()
    {
        var content = Load();

        // Transcribed from "Background Descriptions", p. 83.
        Assert.Equal(
            [
                ("acolyte", "Intelligence/Wisdom/Charisma", new FeatGrant("magic-initiate", SpellList.Cleric), "Insight/Religion", "calligraphers-supplies"),
                ("criminal", "Dexterity/Constitution/Intelligence", new FeatGrant("alert"), "SleightOfHand/Stealth", "thieves-tools"),
                ("sage", "Constitution/Intelligence/Wisdom", new FeatGrant("magic-initiate", SpellList.Wizard), "Arcana/History", "calligraphers-supplies"),
                ("soldier", "Strength/Dexterity/Constitution", new FeatGrant("savage-attacker"), "Athletics/Intimidation", "gaming-set"),
            ],
            content.Backgrounds.Select(b => (b.Id, string.Join("/", b.AbilityScores), b.Feat, string.Join("/", b.SkillProficiencies), b.ToolProficiency)));
        Assert.Equal(
            [
                "Calligrapher's Supplies, Book (prayers), Holy Symbol, 10 Parchment, Robe, 8 GP",
                "2 Dagger, Thieves' Tools, Crowbar, 2 Pouch, Traveler's Clothes, 16 GP",
                "Quarterstaff, Calligrapher's Supplies, Book (history), 8 Parchment, Robe, 8 GP",
                "Spear, Shortbow, 20 Arrows, Gaming Set, Healer's Kit, Quiver, Traveler's Clothes, 14 GP",
            ],
            content.Backgrounds.Select(b => Describe(content, b.Equipment[0])));
        Assert.All(content.Backgrounds, b => Assert.Equal("50 GP", Describe(content, b.Equipment[1])));
    }

    private static string Describe(ContentCatalog content, EquipmentOption option) =>
        string.Join(
            ", ",
            option.Items
                .Select(i => (i.Quantity > 1 ? $"{i.Quantity} " : "") + content.ItemName(i.ItemId) + (i.Note is null ? "" : $" ({i.Note})"))
                .Append($"{option.Gold} GP"));
}
