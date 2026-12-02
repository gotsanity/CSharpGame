using Game.Content;
using Game.Core;
using static Game.Core.AbilityScoreRules;

namespace Game.Tests.Characters;

/// <summary>
/// Creating a level 1 character from the shipped content by the SRD 5.2.1 rules. Expected values are worked by hand
/// from the SRD ("Character Creation" p. 19-23, the class, species and background descriptions, Armor p. 92).
/// </summary>
public class CharacterCreationTests
{
    public static readonly ContentCatalog Content = LoadStarterContent();

    /// <summary>The Standard Array by Class table (p. 21), Str to Cha.</summary>
    public static readonly AbilityScores FighterArray = new(15, 14, 13, 8, 10, 12);

    private static readonly AbilityScores ClericArray = new(14, 8, 13, 10, 15, 12);
    private static readonly AbilityScores WizardArray = new(8, 12, 13, 15, 14, 10);

    /// <summary>A human Fighter Soldier: standard array, +2 Str and +1 Con from the Soldier, Skilled from Versatile.</summary>
    public static CharacterChoices HumanFighter =>
        new("fighter", "human", "soldier", AbilityScoreMethod.StandardArray, FighterArray, PlusTwoPlusOne(Ability.Strength, Ability.Constitution))
        {
            Size = CreatureSize.Medium,
            SpeciesFeat = new FeatGrant("skilled"),
        };

    private static CharacterChoices WoodElfRogue =>
        new("rogue", "elf", "criminal", AbilityScoreMethod.PointBuy, new(8, 15, 14, 12, 10, 8), PlusOneEach([Ability.Dexterity, Ability.Constitution, Ability.Intelligence]))
        {
            SpeciesOptionId = "wood-elf",
        };

    [Fact]
    public void A_human_fighter_soldier_has_the_SRD_scores_hit_points_armor_class_feats_and_equipment()
    {
        var fighter = Create(HumanFighter);

        Assert.Equal(("Fighter", "Human", "Soldier", 1, CreatureSize.Medium), (fighter.ClassName, fighter.SpeciesName, fighter.BackgroundName, fighter.Level, fighter.Size));
        Assert.Equal(new AbilityScores(17, 14, 14, 8, 10, 12), fighter.Scores);
        Assert.Equal(2, fighter.ProficiencyBonus);
        Assert.Equal(12, fighter.HitPointMaximum); // 10 + Con +2
        Assert.Equal(10, fighter.HitDie);
        Assert.Equal(16, fighter.ArmorClass); // Chain Mail: 16, no Dexterity
        Assert.Equal(("chain-mail", false), (fighter.WornArmorId, fighter.HoldsShield));
        Assert.Equal((30, 0), (fighter.SpeedFeet, fighter.DarkvisionFeet));
        Assert.Equal([new FeatGrant("savage-attacker"), new FeatGrant("skilled")], fighter.Feats);
        Assert.Equal(
            [
                "chain-mail", "greatsword", "flail", "8 javelin", "dungeoneers-pack",
                "spear", "shortbow", "20 arrows", "gaming-set", "healers-kit", "quiver", "travelers-clothes",
            ],
            fighter.Equipment.Select(i => i.Quantity > 1 ? $"{i.Quantity} {i.ItemId}" : i.ItemId));
        Assert.Equal(18, fighter.Gold); // 4 + 14
    }

    [Fact]
    public void A_wood_elf_rogue_criminal_by_point_buy_merges_the_daggers_and_tools_both_options_give()
    {
        var rogue = Create(WoodElfRogue);

        Assert.Equal(new AbilityScores(8, 16, 15, 13, 10, 8), rogue.Scores);
        Assert.Equal(10, rogue.HitPointMaximum); // 8 + Con +2
        Assert.Equal(14, rogue.ArmorClass); // Leather Armor 11 + Dex +3
        Assert.Equal("Wood Elf", rogue.SpeciesOptionName);
        Assert.Equal((35, 60), (rogue.SpeedFeet, rogue.DarkvisionFeet));
        Assert.Equal([new FeatGrant("alert")], rogue.Feats);
        Assert.Equal(new EquipmentItem("dagger", 4), rogue.Equipment.Single(i => i.ItemId == "dagger"));
        Assert.Equal(new EquipmentItem("thieves-tools", 2), rogue.Equipment.Single(i => i.ItemId == "thieves-tools"));
        Assert.Equal(24, rogue.Gold); // 8 + 16
    }

    [Fact]
    public void A_dwarf_cleric_wears_chain_shirt_and_shield_and_has_dwarven_toughness()
    {
        var cleric = Create(new("cleric", "dwarf", "acolyte", AbilityScoreMethod.StandardArray, ClericArray, PlusTwoPlusOne(Ability.Wisdom, Ability.Charisma)));

        Assert.Equal(new AbilityScores(14, 8, 13, 10, 17, 13), cleric.Scores);
        Assert.Equal(10, cleric.HitPointMaximum); // 8 + Con +1 + Dwarven Toughness 1
        Assert.Equal(14, cleric.ArmorClass); // Chain Shirt 13 + Dex -1, + Shield 2
        Assert.Equal(("chain-shirt", true), (cleric.WornArmorId, cleric.HoldsShield));
        Assert.Equal((30, 120), (cleric.SpeedFeet, cleric.DarkvisionFeet));
        Assert.Equal([DamageType.Poison], cleric.Resistances);
        Assert.Equal([new FeatGrant("magic-initiate", SpellList.Cleric)], cleric.Feats);
    }

    [Fact]
    public void A_gnome_wizard_who_takes_gold_instead_of_equipment_has_no_armor()
    {
        var wizard = Create(new("wizard", "gnome", "sage", AbilityScoreMethod.StandardArray, WizardArray, PlusTwoPlusOne(Ability.Intelligence, Ability.Constitution))
        {
            SpeciesOptionId = "rock-gnome",
            ClassEquipment = EquipmentChoice.B,
            BackgroundEquipment = EquipmentChoice.B,
        });

        Assert.Equal(new AbilityScores(8, 12, 14, 17, 14, 10), wizard.Scores);
        Assert.Equal(8, wizard.HitPointMaximum); // 6 + Con +2
        Assert.Equal(11, wizard.ArmorClass); // 10 + Dex +1
        Assert.Equal(CreatureSize.Small, wizard.Size);
        Assert.Empty(wizard.Equipment);
        Assert.Equal(105, wizard.Gold); // 55 + 50
        Assert.Null(wizard.WornArmorId);
    }

    [Fact]
    public void Species_options_set_darkvision_speed_and_resistance()
    {
        var drow = Create(WoodElfRogue with { SpeciesOptionId = "drow" });
        var goliath = Create(WoodElfRogue with { SpeciesId = "goliath", SpeciesOptionId = "stones-endurance" });
        var redDragonborn = Create(WoodElfRogue with { SpeciesId = "dragonborn", SpeciesOptionId = "red" });

        Assert.Equal((30, 120), (drow.SpeedFeet, drow.DarkvisionFeet));
        Assert.Equal((35, 0), (goliath.SpeedFeet, goliath.DarkvisionFeet));
        Assert.Equal([DamageType.Fire], redDragonborn.Resistances);
    }

    [Fact]
    public void Heavy_armor_without_the_Strength_it_needs_costs_10_feet_of_Speed()
    {
        // Chain Mail needs Strength 13 (p. 92). Dexterity first: Str 8 + Soldier's +1 is 9.
        var weak = Create(HumanFighter with { BaseScores = new(8, 15, 14, 12, 10, 13), BackgroundIncreases = PlusOneEach([Ability.Strength, Ability.Dexterity, Ability.Constitution]) });

        Assert.Equal(9, weak.Scores.Strength);
        Assert.Equal(20, weak.SpeedFeet);
        Assert.Equal(16, weak.ArmorClass);
    }

    // A Dexterity of 8 (-1) in each kind of armor (p. 92): Light adds all of the modifier, Medium adds it up to +2
    // (a penalty still applies), Heavy ignores Dexterity entirely, and without armor AC is 10 + the modifier.
    [Theory]
    [InlineData("fighter", "soldier", "A", 16)] // Chain Mail (Heavy): 16
    [InlineData("fighter", "soldier", "B", 11)] // Studded Leather Armor (Light): 12 - 1
    [InlineData("cleric", "acolyte", "A", 14)] // Chain Shirt (Medium): 13 - 1, + Shield 2
    [InlineData("rogue", "criminal", "A", 10)] // Leather Armor (Light): 11 - 1
    [InlineData("wizard", "sage", "A", 9)] // no armor: 10 - 1
    public void A_negative_Dexterity_modifier_applies_to_Armor_Class_except_in_Heavy_armor(string @class, string background, string option, int armorClass)
    {
        var abilities = Content.Backgrounds.Single(b => b.Id == background).AbilityScores;
        var increases = IncreaseOptions(abilities).First(i => i.Dexterity == 0);
        var choices = new CharacterChoices(@class, "orc", background, AbilityScoreMethod.PointBuy, new(15, 8, 15, 15, 8, 8), increases)
        {
            ClassEquipment = Enum.Parse<EquipmentChoice>(option),
        };

        var character = Create(choices);

        Assert.Equal(8, character.Scores.Dexterity);
        Assert.Equal(armorClass, character.ArmorClass);
    }

    [Fact]
    public void A_backgrounds_increase_options_are_the_six_plus_two_plus_one_pairs_and_plus_one_to_each()
    {
        var options = IncreaseOptions([Ability.Strength, Ability.Dexterity, Ability.Constitution]);

        Assert.Equal(
            [
                new AbilityScores(2, 1, 0, 0, 0, 0), new AbilityScores(2, 0, 1, 0, 0, 0), new AbilityScores(1, 2, 0, 0, 0, 0),
                new AbilityScores(0, 2, 1, 0, 0, 0), new AbilityScores(1, 0, 2, 0, 0, 0), new AbilityScores(0, 1, 2, 0, 0, 0),
                new AbilityScores(1, 1, 1, 0, 0, 0),
            ],
            options);
        Assert.Equal(
            ["+2 Strength, +1 Dexterity", "+2 Strength, +1 Constitution", "+2 Dexterity, +1 Strength", "+2 Dexterity, +1 Constitution",
             "+2 Constitution, +1 Strength", "+2 Constitution, +1 Dexterity", "+1 Strength, +1 Dexterity, +1 Constitution"],
            options.Select(DescribeIncreases));
    }

    [Fact]
    public void The_origin_feats_a_human_may_take_leave_out_what_the_background_makes_illegal()
    {
        static IEnumerable<string> Names(string background) =>
            CharacterCreation.SpeciesFeatChoices(Content, Content.Backgrounds.Single(b => b.Id == background))
                .Select(g => g.SpellList is { } list ? $"{g.FeatId}:{list}" : g.FeatId);

        // Soldier gives Savage Attacker, which is not repeatable; Acolyte gives Magic Initiate (Cleric), repeatable
        // only with another list; Sage the same with Wizard.
        Assert.Equal(["alert", "magic-initiate:Cleric", "magic-initiate:Druid", "magic-initiate:Wizard", "skilled"], Names("soldier"));
        Assert.Equal(["alert", "magic-initiate:Druid", "magic-initiate:Wizard", "savage-attacker", "skilled"], Names("acolyte"));
        Assert.Equal(["magic-initiate:Cleric", "magic-initiate:Druid", "magic-initiate:Wizard", "savage-attacker", "skilled"], Names("criminal"));
        Assert.Equal(["alert", "magic-initiate:Cleric", "magic-initiate:Druid", "savage-attacker", "skilled"], Names("sage"));
    }

    [Fact]
    public void Every_legal_origin_feat_choice_creates_a_character()
    {
        foreach (var background in Content.Backgrounds)
        {
            foreach (var feat in CharacterCreation.SpeciesFeatChoices(Content, background))
            {
                var choices = HumanFighter with
                {
                    BackgroundId = background.Id,
                    BackgroundIncreases = IncreaseOptions(background.AbilityScores)[^1],
                    SpeciesFeat = feat,
                };
                Assert.True(CharacterCreation.Create(Content, choices).Succeeded, $"{background.Id} + {feat}");
            }
        }
    }

    [Theory]
    [InlineData("fighter", "soldier", EquipmentChoice.A, "greatsword")] // 2d6 over the Flail's 1d8 and the Spear's 1d6
    [InlineData("fighter", "soldier", EquipmentChoice.B, "scimitar")] // Scimitar and Shortsword tie at 1d6: the first listed
    [InlineData("cleric", "acolyte", EquipmentChoice.A, "mace")] // the only weapon
    [InlineData("rogue", "criminal", EquipmentChoice.A, "shortsword")] // 1d6 over the Dagger's 1d4
    [InlineData("wizard", "sage", EquipmentChoice.A, "dagger")] // Finesse Dex +2 (1d4 + 2) over the Quarterstaff with Str -1 (1d6 - 1)
    [InlineData("fighter", "soldier", EquipmentChoice.C, "spear")] // gold only: the Soldier's Spear
    public void The_wielded_weapon_is_the_best_proficient_melee_weapon_in_the_equipment(string @class, string background, EquipmentChoice option, string weapon)
    {
        var abilities = Content.Backgrounds.Single(b => b.Id == background).AbilityScores;
        var choices = new CharacterChoices(@class, "orc", background, AbilityScoreMethod.StandardArray, new(8, 14, 13, 15, 12, 10), IncreaseOptions(abilities)[^1])
        {
            ClassEquipment = option,
        };

        Assert.Equal(weapon, Create(choices).WieldedWeaponId);
    }

    [Fact]
    public void A_held_Shield_leaves_two_handed_weapons_unwielded()
    {
        // No SRD starting package pairs a Shield with a two-handed weapon, so give the Fighter's option A a Shield.
        var fighter = Content.Classes.Single(c => c.Id == "fighter");
        var withShield = fighter with
        {
            StartingEquipment = new([fighter.StartingEquipment[0] with { Items = new([.. fighter.StartingEquipment[0].Items, new EquipmentItem("shield")]) }]),
        };
        var content = new ContentCatalog(
            Content.Monsters, Content.Weapons, Content.Armor, Content.Gear, Content.Classes.Select(c => c.Id == "fighter" ? withShield : c),
            Content.Species, Content.Backgrounds, Content.Feats);

        var character = CharacterCreation.Create(content, HumanFighter).Character!;

        Assert.True(character.HoldsShield);
        Assert.Equal("flail", character.WieldedWeaponId); // not the two-handed Greatsword
        Assert.Equal("greatsword", Create(HumanFighter).WieldedWeaponId);
    }

    [Fact]
    public void Creation_is_deterministic()
    {
        Assert.Equal(Create(HumanFighter), CharacterCreation.Create(LoadStarterContent(), HumanFighter).Character);
    }

    [Fact]
    public void The_standard_array_is_15_14_13_12_10_and_8()
    {
        Assert.Equal([15, 14, 13, 12, 10, 8], StandardArray);
    }

    [Theory]
    [InlineData(15, 15, 13, 12, 10, 8)]
    [InlineData(15, 14, 13, 12, 10, 10)]
    [InlineData(16, 14, 13, 12, 10, 8)]
    public void A_standard_array_assignment_must_use_exactly_the_SRD_values(int str, int dex, int con, int @int, int wis, int cha)
    {
        var errors = Errors(HumanFighter with { BaseScores = new(str, dex, con, @int, wis, cha) });

        Assert.Equal([$"The standard array assigns 15, 14, 13, 12, 10 and 8, one to each ability, not {str}, {dex}, {con}, {@int}, {wis}, {cha}."], errors);
    }

    [Theory]
    [InlineData(8, 0)]
    [InlineData(9, 1)]
    [InlineData(10, 2)]
    [InlineData(11, 3)]
    [InlineData(12, 4)]
    [InlineData(13, 5)]
    [InlineData(14, 7)]
    [InlineData(15, 9)]
    public void Point_buy_costs_follow_the_SRD_table(int score, int cost)
    {
        Assert.Equal(cost, PointCost(score));
    }

    [Theory]
    [InlineData(15, 15, 15, 8, 8, 8)]
    [InlineData(15, 15, 11, 10, 10, 10)]
    [InlineData(13, 13, 13, 12, 12, 12)]
    [InlineData(8, 8, 8, 8, 8, 8)]
    public void Point_buy_accepts_any_allocation_within_the_27_point_budget(int str, int dex, int con, int @int, int wis, int cha)
    {
        var choices = HumanFighter with { Method = AbilityScoreMethod.PointBuy, BaseScores = new(str, dex, con, @int, wis, cha) };

        Assert.True(CharacterCreation.Create(Content, choices).Succeeded);
    }

    [Theory]
    [InlineData(15, 15, 15, 9, 8, 8, "Point buy has 27 points to spend, but 15, 15, 15, 9, 8, 8 costs 28.")]
    [InlineData(14, 14, 14, 14, 14, 14, "Point buy has 27 points to spend, but 14, 14, 14, 14, 14, 14 costs 42.")]
    [InlineData(16, 8, 8, 8, 8, 8, "Point buy allows scores from 8 to 15 only, not 16, 8, 8, 8, 8, 8.")]
    [InlineData(7, 15, 15, 15, 8, 8, "Point buy allows scores from 8 to 15 only, not 7, 15, 15, 15, 8, 8.")]
    public void Point_buy_rejects_allocations_over_budget_or_outside_the_score_limits(int str, int dex, int con, int @int, int wis, int cha, string error)
    {
        var choices = HumanFighter with { Method = AbilityScoreMethod.PointBuy, BaseScores = new(str, dex, con, @int, wis, cha) };

        Assert.Equal([error], Errors(choices));
    }

    [Theory]
    [InlineData(3, -4)]
    [InlineData(8, -1)]
    [InlineData(9, -1)]
    [InlineData(10, 0)]
    [InlineData(11, 0)]
    [InlineData(15, 2)]
    [InlineData(17, 3)]
    [InlineData(20, 5)]
    public void Ability_modifiers_follow_the_SRD_table(int score, int modifier)
    {
        Assert.Equal(modifier, Modifier(score));
    }

    public static TheoryData<AbilityScores> BadIncreases =>
    [
        PlusTwoPlusOne(Ability.Strength, Ability.Wisdom), // Wisdom is not a Soldier ability
        All(0).With(Ability.Strength, 2).With(Ability.Dexterity, 2),
        All(0).With(Ability.Strength, 1).With(Ability.Dexterity, 1),
        All(0).With(Ability.Strength, 3),
        All(0),
        PlusOneEach([Ability.Strength, Ability.Dexterity, Ability.Charisma]),
        All(0).With(Ability.Strength, 2).With(Ability.Dexterity, 1).With(Ability.Constitution, -1),
    ];

    [Theory]
    [MemberData(nameof(BadIncreases))]
    public void Background_increases_must_be_plus_two_and_plus_one_or_plus_one_to_each_of_its_three_abilities(AbilityScores increases)
    {
        Assert.Equal(
            ["The Soldier background increases Strength, Dexterity, Constitution: one by 2 and another by 1, or all three by 1."],
            Errors(HumanFighter with { BackgroundIncreases = increases }));
    }

    [Fact]
    public void A_species_choice_must_be_made_and_be_one_of_its_options()
    {
        Assert.Equal(
            ["Choose the Elf species' Elven Lineage: one of Drow, High Elf, Wood Elf."],
            Errors(WoodElfRogue with { SpeciesOptionId = null }));
        Assert.Equal(
            ["Choose the Elf species' Elven Lineage: one of Drow, High Elf, Wood Elf."],
            Errors(WoodElfRogue with { SpeciesOptionId = "rock-gnome" }));
        Assert.Equal(
            ["The Orc species has no choice to make, but \"wood-elf\" was chosen."],
            Errors(WoodElfRogue with { SpeciesId = "orc" }));
    }

    [Fact]
    public void A_human_chooses_Medium_or_Small_and_other_species_keep_their_size()
    {
        Assert.Equal(CreatureSize.Small, Create(HumanFighter with { Size = CreatureSize.Small }).Size);
        Assert.Equal(["The Human species may be Medium or Small; choose one."], Errors(HumanFighter with { Size = null }));
        Assert.Equal(["The Elf species is Medium, not Small."], Errors(WoodElfRogue with { Size = CreatureSize.Small }));
    }

    [Fact]
    public void A_human_gains_an_Origin_feat_of_their_choice_and_others_do_not()
    {
        Assert.Equal(["The Human species gives an Origin feat of your choice; choose one."], Errors(HumanFighter with { SpeciesFeat = null }));
        Assert.Equal(
            ["The Elf species gives no feat, but \"skilled\" was chosen."],
            Errors(WoodElfRogue with { SpeciesFeat = new FeatGrant("skilled") }));
        Assert.Equal(
            [new FeatGrant("savage-attacker"), new FeatGrant("alert")],
            Create(HumanFighter with { SpeciesFeat = new FeatGrant("alert") }).Feats);
    }

    [Fact]
    public void A_feat_that_is_not_repeatable_cannot_be_taken_twice()
    {
        Assert.Equal(
            ["Savage Attacker can be taken only once, and the Soldier background already gives it."],
            Errors(HumanFighter with { SpeciesFeat = new FeatGrant("savage-attacker") }));
    }

    [Fact]
    public void Magic_Initiate_needs_a_spell_list_and_taken_twice_a_different_one()
    {
        var acolyte = HumanFighter with { BackgroundId = "acolyte", BackgroundIncreases = PlusOneEach([Ability.Intelligence, Ability.Wisdom, Ability.Charisma]) };

        Assert.Equal(
            ["Magic Initiate needs a spell list: one of Cleric, Druid, Wizard."],
            Errors(acolyte with { SpeciesFeat = new FeatGrant("magic-initiate") }));
        Assert.Equal(
            ["Magic Initiate taken again must use a different spell list than the Acolyte background's Cleric."],
            Errors(acolyte with { SpeciesFeat = new FeatGrant("magic-initiate", SpellList.Cleric) }));
        Assert.Equal(
            [new FeatGrant("magic-initiate", SpellList.Cleric), new FeatGrant("magic-initiate", SpellList.Druid)],
            Create(acolyte with { SpeciesFeat = new FeatGrant("magic-initiate", SpellList.Druid) }).Feats);
        Assert.Equal(["Skilled draws on no spell list."], Errors(HumanFighter with { SpeciesFeat = new FeatGrant("skilled", SpellList.Wizard) }));
    }

    [Fact]
    public void Equipment_options_must_be_ones_the_class_and_background_offer()
    {
        Assert.Equal(["The Rogue class offers equipment options A, B, not C."], Errors(WoodElfRogue with { ClassEquipment = EquipmentChoice.C }));
        Assert.Equal(["The Criminal background offers equipment options A, B, not C."], Errors(WoodElfRogue with { BackgroundEquipment = EquipmentChoice.C }));
        Assert.Equal(155 + 50, Create(HumanFighter with { ClassEquipment = EquipmentChoice.C, BackgroundEquipment = EquipmentChoice.B }).Gold);
    }

    [Fact]
    public void Unknown_class_species_or_background_ids_are_errors()
    {
        Assert.Equal(
            ["There is no class \"bard\".", "There is no species \"kobold\".", "There is no background \"noble\"."],
            Errors(HumanFighter with { ClassId = "bard", SpeciesId = "kobold", BackgroundId = "noble" }));
    }

    private static Character Create(CharacterChoices choices)
    {
        var result = CharacterCreation.Create(Content, choices);
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Errors));
        Assert.Empty(result.Errors);
        return result.Character!;
    }

    private static IEnumerable<string> Errors(CharacterChoices choices)
    {
        var result = CharacterCreation.Create(Content, choices);
        Assert.Null(result.Character);
        return result.Errors;
    }

    private static ContentCatalog LoadStarterContent()
    {
        var result = StarterContent.Load();
        Assert.True(result.Succeeded, result.Describe());
        return result.Content!;
    }
}
