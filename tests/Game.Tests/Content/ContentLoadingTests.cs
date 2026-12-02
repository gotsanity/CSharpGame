using Game.Content;
using Game.Core;

namespace Game.Tests.Content;

public class ContentLoadingTests
{
    private const string GoblinWarrior = """
        {
          "monsters": [
            {
              "id": "goblin-warrior",
              "name": "Goblin Warrior",
              "srdPage": 290,
              "size": "small",
              "type": "fey",
              "armorClass": 15,
              "hitPoints": 10,
              "hitDice": "3d6",
              "speed": { "walk": 30 },
              "abilities": { "str": 8, "dex": 15, "con": 10, "int": 10, "wis": 8, "cha": 8 },
              "senses": { "darkvision": 60 },
              "challengeRating": "1/4",
              "experiencePoints": 50,
              "glyph": "g"
            }
          ]
        }
        """;

    [Fact]
    public void A_valid_monster_loads_into_a_monster_entry()
    {
        var result = ContentLoader.Load("monsters.json", GoblinWarrior, BehaviorRegistry.Empty);

        Assert.Empty(result.Errors);
        var goblin = Assert.Single(result.Content!.Monsters);
        Assert.Equal("goblin-warrior", goblin.Id);
        Assert.Equal("Goblin Warrior", goblin.Name);
        Assert.Equal(290, goblin.SrdPage);
        Assert.Equal(CreatureSize.Small, goblin.Size);
        Assert.Equal("fey", goblin.Type);
        Assert.Equal(15, goblin.ArmorClass);
        Assert.Equal(10, goblin.HitPoints);
        Assert.Equal(new Dice(3, 6, 0), goblin.HitDice);
        Assert.Equal(30, goblin.Speed.Walk);
        Assert.Equal(new AbilityScores(8, 15, 10, 10, 8, 8), goblin.Abilities);
        Assert.Equal(60, goblin.DarkvisionFeet);
        Assert.Equal("1/4", goblin.ChallengeRating);
        Assert.Equal(50, goblin.ExperiencePoints);
        Assert.Equal('g', goblin.Glyph);
        Assert.Empty(goblin.Behaviors);
    }

    [Fact]
    public void Valid_weapons_load_into_weapon_entries()
    {
        const string json = """
            {
              "weapons": [
                {
                  "id": "longsword", "name": "Longsword", "srdPage": 91,
                  "category": "martial", "kind": "melee",
                  "damage": "1d8", "damageType": "slashing",
                  "properties": ["versatile"], "versatileDamage": "1d10",
                  "mastery": "sap"
                },
                {
                  "id": "dagger", "name": "Dagger", "srdPage": 91,
                  "category": "simple", "kind": "melee",
                  "damage": "1d4", "damageType": "piercing",
                  "properties": ["finesse", "light", "thrown"], "range": { "normal": 20, "long": 60 },
                  "mastery": "nick"
                }
              ]
            }
            """;

        var result = ContentLoader.Load("weapons.json", json, BehaviorRegistry.Empty);

        Assert.Empty(result.Errors);
        var weapons = result.Content!.Weapons;
        Assert.Equal(["dagger", "longsword"], weapons.Select(w => w.Id));
        Assert.Equal(
            new WeaponDefinition(
                "dagger", "Dagger", 91, WeaponCategory.Simple, WeaponRange.Melee, new Dice(1, 4, 0), DamageType.Piercing,
                WeaponProperties.Finesse | WeaponProperties.Light | WeaponProperties.Thrown, null, new RangeFeet(20, 60), WeaponMastery.Nick),
            weapons[0]);
        Assert.Equal(
            new WeaponDefinition(
                "longsword", "Longsword", 91, WeaponCategory.Martial, WeaponRange.Melee, new Dice(1, 8, 0), DamageType.Slashing,
                WeaponProperties.Versatile, new Dice(1, 10, 0), null, WeaponMastery.Sap),
            weapons[1]);
    }

    [Fact]
    public void Valid_armor_loads_into_armor_entries()
    {
        const string json = """
            {
              "armor": [
                { "id": "leather-armor", "name": "Leather Armor", "srdPage": 92, "category": "light", "armorClass": 11 },
                { "id": "chain-shirt", "name": "Chain Shirt", "srdPage": 92, "category": "medium", "armorClass": 13, "maxDexterityBonus": 2 },
                {
                  "id": "chain-mail", "name": "Chain Mail", "srdPage": 92, "category": "heavy", "armorClass": 16,
                  "strengthRequirement": 13, "stealthDisadvantage": true
                },
                { "id": "shield", "name": "Shield", "srdPage": 92, "category": "shield", "armorClass": 2 }
              ]
            }
            """;

        var result = ContentLoader.Load("armor.json", json, BehaviorRegistry.Empty);

        Assert.Empty(result.Errors);
        Assert.Equal(
            [
                new ArmorDefinition("chain-mail", "Chain Mail", 92, ArmorCategory.Heavy, 16, 0, 13, true),
                new ArmorDefinition("chain-shirt", "Chain Shirt", 92, ArmorCategory.Medium, 13, 2, 0, false),
                new ArmorDefinition("leather-armor", "Leather Armor", 92, ArmorCategory.Light, 11, null, 0, false),
                new ArmorDefinition("shield", "Shield", 92, ArmorCategory.Shield, 2, 0, 0, false),
            ],
            result.Content!.Armor);
    }

    [Fact]
    public void Content_split_across_files_loads_as_one_body_of_content()
    {
        var result = ContentLoader.Load(
            [new ContentSource("monsters.json", GoblinWarrior), new ContentSource("armor.json", """{ "armor": [] }""")],
            BehaviorRegistry.Empty);

        Assert.True(result.Succeeded);
        Assert.Single(result.Content!.Monsters);
    }

    [Fact]
    public void Malformed_JSON_is_an_error_naming_the_file_and_line()
    {
        var result = ContentLoader.Load("monsters.json", "{\n  \"monsters\": [ { \"id\": \"x\" ]\n}", BehaviorRegistry.Empty);

        Assert.Null(result.Content);
        var error = Assert.Single(result.Errors);
        Assert.Equal("monsters.json", error.Source);
        Assert.Null(error.Entry);
        Assert.StartsWith("malformed JSON (line 2)", error.Message);
    }

    [Fact]
    public void A_missing_required_field_is_an_error_naming_the_file_entry_and_field()
    {
        var result = ContentLoader.Load("monsters.json", GoblinWarrior.Replace("\"armorClass\": 15,", ""), BehaviorRegistry.Empty);

        Assert.Null(result.Content);
        var error = Assert.Single(result.Errors);
        Assert.Equal("monsters.json, monster 'goblin-warrior': missing required field 'armorClass'", error.ToString());
    }

    [Fact]
    public void A_missing_nested_field_names_its_full_path()
    {
        var result = ContentLoader.Load("monsters.json", GoblinWarrior.Replace("\"wis\": 8, ", ""), BehaviorRegistry.Empty);

        var error = Assert.Single(result.Errors);
        Assert.Equal("monsters.json, monster 'goblin-warrior': missing required field 'abilities.wis'", error.ToString());
    }

    [Theory]
    [InlineData("\"armorClass\": 15", "\"armorClass\": 0", "'armorClass' must be between 1 and 30, not 0")]
    [InlineData("\"str\": 8", "\"str\": 31", "'abilities.str' must be between 1 and 30, not 31")]
    [InlineData("\"srdPage\": 290", "\"srdPage\": 400", "'srdPage' must be between 1 and 364, not 400")]
    [InlineData("\"walk\": 30", "\"walk\": -5", "'speed.walk' must be between 5 and 300, not -5")]
    [InlineData("\"challengeRating\": \"1/4\"", "\"challengeRating\": \"1/3\"", "'challengeRating' must be 0, 1/8, 1/4, 1/2 or a whole number from 1 to 30, not \"1/3\"")]
    [InlineData("\"hitPoints\": 10", "\"hitPoints\": 11", "'hitPoints' must be the average of its hit dice 3d6 (10), not 11")]
    [InlineData("\"size\": \"small\"", "\"size\": \"smallish\"", "'size' must be one of tiny, small, medium, large, huge, gargantuan, not \"smallish\"")]
    [InlineData("\"glyph\": \"g\"", "\"glyph\": \"@\"", "'glyph' must be a single printable ASCII character other than #, ., @ and >, not \"@\"")]
    [InlineData("\"glyph\": \"g\"", "\"glyph\": \">\"", "'glyph' must be a single printable ASCII character other than #, ., @ and >, not \">\"")]
    [InlineData("\"glyph\": \"g\"", "\"glyph\": \"#\"", "'glyph' must be a single printable ASCII character other than #, ., @ and >, not \"#\"")]
    [InlineData("\"hitDice\": \"3d6\"", "\"hitDice\": \"three d six\"", "'hitDice' must be a dice expression such as \"1d8\" or \"3d6 - 3\", not \"three d six\"")]
    public void An_out_of_range_or_invalid_value_is_an_error_naming_the_entry_field_and_problem(string field, string bad, string message)
    {
        Assert.Contains(field, GoblinWarrior);

        var result = ContentLoader.Load("monsters.json", GoblinWarrior.Replace(field, bad), BehaviorRegistry.Empty);

        Assert.Null(result.Content);
        var error = Assert.Single(result.Errors);
        Assert.Equal(new ContentError("monsters.json", "monster 'goblin-warrior'", message), error);
    }

    [Fact]
    public void An_unknown_field_is_an_error_so_typos_are_not_ignored()
    {
        var result = ContentLoader.Load("monsters.json", GoblinWarrior.Replace("\"armorClass\"", "\"armourClass\""), BehaviorRegistry.Empty);

        Assert.Equal(
            [
                "monsters.json, monster 'goblin-warrior': missing required field 'armorClass'",
                "monsters.json, monster 'goblin-warrior': 'armourClass' is not a known field",
            ],
            result.Errors.Select(e => e.ToString()));
    }

    [Fact]
    public void An_entry_without_a_usable_id_is_named_by_its_position()
    {
        var result = ContentLoader.Load("monsters.json", GoblinWarrior.Replace("\"id\": \"goblin-warrior\",", ""), BehaviorRegistry.Empty);

        Assert.Equal(["monsters.json, monsters[0]: missing required field 'id'"], result.Errors.Select(e => e.ToString()));
    }

    [Fact]
    public void Every_problem_in_every_file_is_reported_in_one_load()
    {
        var result = ContentLoader.Load(
            [
                new ContentSource("a.json", GoblinWarrior.Replace("\"armorClass\": 15", "\"armorClass\": 99")),
                new ContentSource("b.json", "not json"),
                new ContentSource("c.json", """{ "spells": [] }"""),
            ],
            BehaviorRegistry.Empty);

        Assert.Equal(["a.json", "b.json", "c.json"], result.Errors.Select(e => e.Source));
    }

    [Fact]
    public void The_same_id_twice_is_an_error_naming_both_files()
    {
        var result = ContentLoader.Load(
            [new ContentSource("a.json", GoblinWarrior), new ContentSource("b.json", GoblinWarrior)],
            BehaviorRegistry.Empty);

        Assert.Equal(
            ["b.json, monster 'goblin-warrior': 'id' duplicates the monster 'goblin-warrior' already loaded from a.json"],
            result.Errors.Select(e => e.ToString()));
    }

    [Fact]
    public void A_weapon_that_is_versatile_without_versatile_damage_is_an_error()
    {
        const string json = """
            { "weapons": [ {
              "id": "longsword", "name": "Longsword", "srdPage": 91, "category": "martial", "kind": "melee",
              "damage": "1d8", "damageType": "slashing", "properties": ["versatile"], "mastery": "sap"
            } ] }
            """;

        var result = ContentLoader.Load("weapons.json", json, BehaviorRegistry.Empty);

        Assert.Equal(
            ["weapons.json, weapon 'longsword': 'versatileDamage' must be given exactly when the weapon has the versatile property"],
            result.Errors.Select(e => e.ToString()));
    }

    [Fact]
    public void Medium_armor_without_its_dexterity_cap_is_an_error()
    {
        const string json = """{ "armor": [ { "id": "hide-armor", "name": "Hide Armor", "srdPage": 92, "category": "medium", "armorClass": 12 } ] }""";

        var result = ContentLoader.Load("armor.json", json, BehaviorRegistry.Empty);

        Assert.Equal(
            ["armor.json, armor 'hide-armor': 'maxDexterityBonus' is required for medium armor"],
            result.Errors.Select(e => e.ToString()));
    }

    [Fact]
    public void A_known_behavior_script_name_resolves_to_the_registered_script()
    {
        var nimbleEscape = new TestScript("nimble-escape");
        var registry = new BehaviorRegistry([nimbleEscape, new TestScript("pack-tactics")]);
        var json = GoblinWarrior.Replace("\"glyph\": \"g\"", "\"glyph\": \"g\", \"behaviors\": [\"nimble-escape\"]");

        var result = ContentLoader.Load("monsters.json", json, registry);

        Assert.Empty(result.Errors);
        Assert.Same(nimbleEscape, Assert.Single(result.Content!.Monsters[0].Behaviors));
    }

    [Fact]
    public void An_unknown_behavior_script_name_is_an_error()
    {
        var registry = new BehaviorRegistry([new TestScript("nimble-escape")]);
        var json = GoblinWarrior.Replace("\"glyph\": \"g\"", "\"glyph\": \"g\", \"behaviors\": [\"nimble-escape\", \"flying-kick\"]");

        var result = ContentLoader.Load("monsters.json", json, registry);

        Assert.Null(result.Content);
        Assert.Equal(
            ["monsters.json, monster 'goblin-warrior': 'behaviors[1]' names an unknown behavior script \"flying-kick\" (known scripts: nimble-escape)"],
            result.Errors.Select(e => e.ToString()));
    }

    [Theory]
    [InlineData("monsters", "monster 'goblin-warrior'")]
    [InlineData("weapons", "weapon 'dagger'")]
    [InlineData("armor", "armor 'shield'")]
    public void Every_entry_needs_an_SRD_page_reference(string section, string entry)
    {
        var json = section switch
        {
            "monsters" => GoblinWarrior,
            "weapons" => """{ "weapons": [ { "id": "dagger", "name": "Dagger", "srdPage": 91, "category": "simple", "kind": "melee", "damage": "1d4", "damageType": "piercing", "properties": ["finesse", "light", "thrown"], "range": { "normal": 20, "long": 60 }, "mastery": "nick" } ] }""",
            _ => """{ "armor": [ { "id": "shield", "name": "Shield", "srdPage": 92, "category": "shield", "armorClass": 2 } ] }""",
        };
        Assert.True(ContentLoader.Load("x.json", json, BehaviorRegistry.Empty).Succeeded);

        var withoutPage = System.Text.RegularExpressions.Regex.Replace(json, "\"srdPage\": \\d+,", string.Empty);
        var result = ContentLoader.Load("x.json", withoutPage, BehaviorRegistry.Empty);

        Assert.Null(result.Content);
        Assert.Equal([$"x.json, {entry}: missing required field 'srdPage'"], result.Errors.Select(e => e.ToString()));
    }

    /// <summary>Product Identity excluded from the SRD (docs/research/tui-and-srd.md, "Trademarks and terms to avoid").</summary>
    public static TheoryData<string> ProductIdentity =>
    [
        "beholder", "gauth", "carrion crawler", "tanar'ri", "baatezu", "displacer beast", "githyanki", "githzerai",
        "mind flayer", "illithid", "umber hulk", "yuan-ti", "Forgotten Realms", "Faerûn", "Underdark", "Sigil",
        "Lady of Pain", "Red Wizard of Thay", "Deck of Many Things",
    ];

    [Theory]
    [MemberData(nameof(ProductIdentity))]
    public void An_entry_named_after_Product_Identity_is_an_error(string name)
    {
        var json = GoblinWarrior.Replace("\"name\": \"Goblin Warrior\"", $"\"name\": \"Elder {name.ToUpperInvariant()}\"");

        var result = ContentLoader.Load("monsters.json", json, BehaviorRegistry.Empty);

        Assert.Null(result.Content);
        var error = Assert.Single(result.Errors);
        Assert.Equal("monster 'goblin-warrior'", error.Entry);
        Assert.Equal($"'name' uses \"{name}\", which is Product Identity excluded from the SRD (ADR-0002)", error.Message);
    }

    [Theory]
    [InlineData("\"id\": \"goblin-warrior\"", "\"id\": \"mind-flayer\"", "id", "mind flayer")]
    [InlineData("\"type\": \"fey\"", "\"type\": \"aberration (beholder)\"", "type", "beholder")]
    public void Product_Identity_is_caught_in_any_field_however_it_is_spelt(string field, string bad, string where, string name)
    {
        var result = ContentLoader.Load("monsters.json", GoblinWarrior.Replace(field, bad), BehaviorRegistry.Empty);

        Assert.Contains(result.Errors, e => e.Message == $"'{where}' uses \"{name}\", which is Product Identity excluded from the SRD (ADR-0002)");
    }

    [Theory]
    [InlineData("Beholders", "beholder")]
    [InlineData("two mind-flayers", "mind flayer")]
    [InlineData("Displacer Beasts", "displacer beast")]
    [InlineData("tanar’ri", "tanar'ri")]
    [InlineData("TANAR‘RI", "tanar'ri")]
    [InlineData("Faerun", "Faerûn")]
    [InlineData("Kuo-toa", "kuo-toa")]
    [InlineData("red slaadi", "slaad")]
    [InlineData("a slaad", "slaad")]
    public void Product_Identity_is_caught_in_plurals_and_other_spellings(string text, string name)
    {
        var json = GoblinWarrior.Replace("\"type\": \"fey\"", $"\"type\": \"{text}\"");

        var result = ContentLoader.Load("monsters.json", json, BehaviorRegistry.Empty);

        Assert.Contains(result.Errors, e => e.Message == $"'type' uses \"{name}\", which is Product Identity excluded from the SRD (ADR-0002)");
    }

    [Fact]
    public void Words_that_merely_contain_a_Product_Identity_name_are_allowed()
    {
        var json = GoblinWarrior.Replace("\"type\": \"fey\"", "\"type\": \"fey (beholderish, gauthic)\"");

        Assert.True(ContentLoader.Load("monsters.json", json, BehaviorRegistry.Empty).Succeeded);
    }

    [Fact]
    public void A_failed_load_describes_every_error_readably()
    {
        var result = ContentLoader.Load("monsters.json", GoblinWarrior.Replace("\"armorClass\": 15", "\"armorClass\": 0"), BehaviorRegistry.Empty);

        Assert.Equal(
            "Content failed to load (1 error):" + Environment.NewLine
            + "  monsters.json, monster 'goblin-warrior': 'armorClass' must be between 1 and 30, not 0" + Environment.NewLine,
            result.Describe());
    }

    private const string Longsword = """
        { "weapons": [ {
          "id": "longsword", "name": "Longsword", "srdPage": 91, "category": "martial", "kind": "melee",
          "damage": "1d8", "damageType": "slashing", "properties": ["versatile", "thrown"], "versatileDamage": "1d10",
          "range": { "normal": 20, "long": 60 }, "mastery": "sap"
        } ] }
        """;

    private const string ChainMail = """
        { "armor": [ {
          "id": "chain-mail", "name": "Chain Mail", "srdPage": 92, "category": "heavy", "armorClass": 16,
          "strengthRequirement": 13, "stealthDisadvantage": true
        } ] }
        """;

    [Theory]
    [InlineData("\"normal\": 20", "\"normal\": 0", "'range.normal' must be between 5 and 1000, not 0")]
    [InlineData("\"long\": 60", "\"long\": 10", "'range.long' must not be shorter than the normal range (20)")]
    [InlineData("\"srdPage\": 91", "\"srdPage\": 0", "'srdPage' must be between 1 and 364, not 0")]
    [InlineData("\"damage\": \"1d8\"", "\"damage\": \"0d8\"", "'damage' must be a dice expression such as \"1d8\" or \"3d6 - 3\", not \"0d8\"")]
    [InlineData("\"mastery\": \"sap\"", "\"mastery\": \"bonk\"", "'mastery' must be one of cleave, graze, nick, push, sap, slow, topple, vex, not \"bonk\"")]
    [InlineData("\"thrown\"]", "\"none\"]", "'properties[1]' must be one of ammunition, finesse, heavy, light, loading, reach, thrown, two-handed, versatile, not \"none\"")]
    public void An_out_of_range_weapon_value_is_an_error(string field, string bad, string message)
    {
        Assert.True(ContentLoader.Load("weapons.json", Longsword, BehaviorRegistry.Empty).Succeeded);

        var result = ContentLoader.Load("weapons.json", Longsword.Replace(field, bad), BehaviorRegistry.Empty);

        Assert.Contains(new ContentError("weapons.json", "weapon 'longsword'", message), result.Errors);
    }

    [Theory]
    [InlineData("\"armorClass\": 16", "\"armorClass\": 0", "'armorClass' must be between 1 and 30, not 0")]
    [InlineData("\"strengthRequirement\": 13", "\"strengthRequirement\": 31", "'strengthRequirement' must be between 1 and 30, not 31")]
    [InlineData("\"stealthDisadvantage\": true", "\"stealthDisadvantage\": \"yes\"", "'stealthDisadvantage' must be true or false")]
    [InlineData("\"category\": \"heavy\"", "\"category\": \"medium\", \"maxDexterityBonus\": 11", "'maxDexterityBonus' must be between 0 and 10, not 11")]
    [InlineData("\"armorClass\": 16", "\"armorClass\": 16, \"maxDexterityBonus\": 2", "'maxDexterityBonus' applies only to medium armor; heavy armor must leave it out")]
    public void An_out_of_range_armor_value_is_an_error(string field, string bad, string message)
    {
        Assert.True(ContentLoader.Load("armor.json", ChainMail, BehaviorRegistry.Empty).Succeeded);

        var result = ContentLoader.Load("armor.json", ChainMail.Replace(field, bad), BehaviorRegistry.Empty);

        Assert.Contains(new ContentError("armor.json", "armor 'chain-mail'", message), result.Errors);
    }

    [Theory]
    [InlineData("1/4", 25, "'experiencePoints' must be 50 for challenge rating 1/4, not 25")]
    [InlineData("2", 50, "'experiencePoints' must be 450 for challenge rating 2, not 50")]
    [InlineData("0", 50, "'experiencePoints' must be 0 or 10 for challenge rating 0, not 50")]
    public void Experience_points_must_match_the_SRD_table_for_the_challenge_rating(string challenge, int xp, string message)
    {
        var json = GoblinWarrior.Replace("\"challengeRating\": \"1/4\"", $"\"challengeRating\": \"{challenge}\"").Replace("\"experiencePoints\": 50", $"\"experiencePoints\": {xp}");

        var result = ContentLoader.Load("monsters.json", json, BehaviorRegistry.Empty);

        Assert.Equal([message], result.Errors.Select(e => e.Message));
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("0", 10)]
    [InlineData("1/8", 25)]
    [InlineData("10", 5900)]
    [InlineData("30", 155000)]
    public void Experience_points_from_the_SRD_table_are_accepted(string challenge, int xp)
    {
        var json = GoblinWarrior.Replace("\"challengeRating\": \"1/4\"", $"\"challengeRating\": \"{challenge}\"").Replace("\"experiencePoints\": 50", $"\"experiencePoints\": {xp}");

        Assert.True(ContentLoader.Load("monsters.json", json, BehaviorRegistry.Empty).Succeeded);
    }

    [Fact]
    public void A_monster_must_be_able_to_walk()
    {
        var result = ContentLoader.Load("monsters.json", GoblinWarrior.Replace("\"walk\": 30", "\"walk\": 0"), BehaviorRegistry.Empty);

        Assert.Equal(["'speed.walk' must be between 5 and 300, not 0"], result.Errors.Select(e => e.Message));
    }

    [Fact]
    public void Hit_points_are_checked_against_hit_dice_even_when_another_field_is_bad()
    {
        var json = GoblinWarrior.Replace("\"armorClass\": 15", "\"armorClass\": 0").Replace("\"hitPoints\": 10", "\"hitPoints\": 11");

        var result = ContentLoader.Load("monsters.json", json, BehaviorRegistry.Empty);

        Assert.Equal(
            ["'armorClass' must be between 1 and 30, not 0", "'hitPoints' must be the average of its hit dice 3d6 (10), not 11"],
            result.Errors.Select(e => e.Message));
    }

    [Fact]
    public void Hit_points_are_not_compared_with_hit_dice_that_did_not_read()
    {
        var result = ContentLoader.Load("monsters.json", GoblinWarrior.Replace("\"hitDice\": \"3d6\"", "\"hitDice\": \"lots\""), BehaviorRegistry.Empty);

        Assert.Equal(["'hitDice' must be a dice expression such as \"1d8\" or \"3d6 - 3\", not \"lots\""], result.Errors.Select(e => e.Message));
    }

    [Fact]
    public void A_catalog_built_by_hand_refuses_two_entries_with_one_id()
    {
        var shield = new ArmorDefinition("shield", "Shield", 92, ArmorCategory.Shield, 2, 0, 0, false);

        Assert.Throws<ArgumentException>(() => new ContentCatalog([], [], [shield, shield with { ArmorClass = 3 }]));
    }

    private sealed class TestScript(string name) : BehaviorScript
    {
        public override string Name { get; } = name;
    }
}
