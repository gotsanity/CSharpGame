using System.Text.RegularExpressions;
using Game.Content;
using Game.Core;

namespace Game.Tests.Content;

/// <summary>Loading the content character creation draws on: classes, species, backgrounds, origin feats and gear.</summary>
public class CharacterContentLoadingTests
{
    private const string Items = """
        {
          "weapons": [
            { "id": "dagger", "name": "Dagger", "srdPage": 91, "category": "simple", "kind": "melee", "damage": "1d4", "damageType": "piercing", "properties": ["finesse", "light", "thrown"], "range": { "normal": 20, "long": 60 }, "mastery": "nick" }
          ],
          "armor": [
            { "id": "leather-armor", "name": "Leather Armor", "srdPage": 92, "category": "light", "armorClass": 11 }
          ],
          "gear": [
            { "id": "thieves-tools", "name": "Thieves' Tools", "srdPage": 94 },
            { "id": "book", "name": "Book", "srdPage": 96 }
          ]
        }
        """;

    private const string Rogue = """
        {
          "classes": [
            {
              "id": "rogue", "name": "Rogue", "srdPage": 61,
              "primaryAbilities": ["dexterity"],
              "hitDie": 8,
              "savingThrows": ["dexterity", "intelligence"],
              "skillProficiencies": { "choose": 4, "from": ["acrobatics", "athletics", "deception", "insight", "stealth"] },
              "weaponProficiencies": [{ "category": "simple" }, { "category": "martial", "withAnyProperty": ["finesse", "light"] }],
              "toolProficiencies": ["thieves-tools"],
              "armorTraining": ["light"],
              "startingEquipment": [
                { "option": "A", "items": [{ "id": "leather-armor" }, { "id": "dagger", "quantity": 2 }, { "id": "thieves-tools" }], "gp": 8 },
                { "option": "B", "gp": 100 }
              ]
            }
          ]
        }
        """;

    private const string Elf = """
        {
          "species": [
            {
              "id": "elf", "name": "Elf", "srdPage": 84,
              "sizes": ["medium"], "speed": 30, "darkvision": 60,
              "choice": {
                "name": "Elven Lineage",
                "options": [
                  { "id": "drow", "name": "Drow", "darkvision": 120 },
                  { "id": "wood-elf", "name": "Wood Elf", "speed": 35 }
                ]
              },
              "traits": ["Fey Ancestry", "Trance"]
            }
          ]
        }
        """;

    private const string Sage = """
        {
          "backgrounds": [
            {
              "id": "sage", "name": "Sage", "srdPage": 83,
              "abilityScores": ["constitution", "intelligence", "wisdom"],
              "feat": { "id": "magic-initiate", "spellList": "wizard" },
              "skillProficiencies": ["arcana", "history"],
              "toolProficiency": "thieves-tools",
              "equipment": [
                { "option": "A", "items": [{ "id": "book", "note": "history" }], "gp": 8 },
                { "option": "B", "gp": 50 }
              ]
            }
          ]
        }
        """;

    private const string Feats = """
        {
          "feats": [
            { "id": "magic-initiate", "name": "Magic Initiate", "srdPage": 87, "category": "origin", "repeatable": true, "spellLists": ["cleric", "druid", "wizard"] },
            { "id": "alert", "name": "Alert", "srdPage": 87, "category": "origin" }
          ]
        }
        """;

    [Fact]
    public void A_class_species_background_feat_and_gear_load_into_their_entries()
    {
        var content = Load(Valid());

        var rogue = Assert.Single(content.Classes);
        Assert.Equal(
            ("rogue", "Rogue", 61, 8, new SkillChoice(4, new([Skill.Acrobatics, Skill.Athletics, Skill.Deception, Skill.Insight, Skill.Stealth]))),
            (rogue.Id, rogue.Name, rogue.SrdPage, rogue.HitDie, rogue.Skills));
        Assert.Equal([Ability.Dexterity], rogue.PrimaryAbilities);
        Assert.Equal([Ability.Dexterity, Ability.Intelligence], rogue.SavingThrows);
        Assert.Equal(
            [new WeaponProficiency(WeaponCategory.Simple), new WeaponProficiency(WeaponCategory.Martial, WeaponProperties.Finesse | WeaponProperties.Light)],
            rogue.WeaponProficiencies);
        Assert.Equal([ArmorCategory.Light], rogue.ArmorTraining);
        Assert.Equal(["thieves-tools"], rogue.ToolProficiencies);
        Assert.Equal(
            [
                new EquipmentOption(EquipmentChoice.A, new([new EquipmentItem("leather-armor"), new EquipmentItem("dagger", 2), new EquipmentItem("thieves-tools")]), 8),
                new EquipmentOption(EquipmentChoice.B, new([]), 100),
            ],
            rogue.StartingEquipment);

        var elf = Assert.Single(content.Species);
        Assert.Equal(("elf", "Elf", 84, 30, 60), (elf.Id, elf.Name, elf.SrdPage, elf.SpeedFeet, elf.DarkvisionFeet));
        Assert.Equal([CreatureSize.Medium], elf.Sizes);
        Assert.Equal("Elven Lineage", elf.Choice!.Name);
        Assert.Equal([new SpeciesOption("drow", "Drow", null, 120), new SpeciesOption("wood-elf", "Wood Elf", 35)], elf.Choice.Options);
        Assert.Equal(["Fey Ancestry", "Trance"], elf.Traits);

        var sage = Assert.Single(content.Backgrounds);
        Assert.Equal([Ability.Constitution, Ability.Intelligence, Ability.Wisdom], sage.AbilityScores);
        Assert.Equal(new FeatGrant("magic-initiate", SpellList.Wizard), sage.Feat);
        Assert.Equal([Skill.Arcana, Skill.History], sage.SkillProficiencies);
        Assert.Equal(new EquipmentItem("book", 1, "history"), sage.Equipment[0].Items.Single());

        var magicInitiate = content.Feats.Single(f => f.Id == "magic-initiate");
        Assert.True(magicInitiate.Repeatable);
        Assert.Equal([SpellList.Cleric, SpellList.Druid, SpellList.Wizard], magicInitiate.SpellLists);
        Assert.False(content.Feats.Single(f => f.Id == "alert").Repeatable);

        Assert.Equal(new GearDefinition("thieves-tools", "Thieves' Tools", 94), content.Gear.Single(g => g.Id == "thieves-tools"));
        Assert.Equal("Leather Armor", content.ItemName("leather-armor"));
        Assert.Equal("Dagger", content.ItemName("dagger"));
        Assert.Equal("Book", content.ItemName("book"));
        Assert.Null(content.ItemName("greatsword"));
    }

    [Theory]
    [InlineData("classes", "class 'rogue'")]
    [InlineData("species", "species 'elf'")]
    [InlineData("backgrounds", "background 'sage'")]
    [InlineData("feats", "feat 'alert'")]
    [InlineData("gear", "gear 'book'")]
    public void Every_character_entry_needs_an_SRD_page_reference(string section, string entry)
    {
        var sources = Valid().ToList();
        var index = sources.FindIndex(s => s.Json.Contains($"\"{section}\"", StringComparison.Ordinal));
        var id = entry.Split('\'')[1];
        sources[index] = sources[index] with
        {
            Json = Regex.Replace(sources[index].Json, $"(\"id\": \"{id}\", \"name\": \"[^\"]+\"),\\s*\"srdPage\": \\d+", "$1"),
        };

        var result = ContentLoader.Load(sources, BehaviorRegistry.Empty);

        Assert.Equal([$"{sources[index].Name}, {entry}: missing required field 'srdPage'"], result.Errors.Select(e => e.ToString()));
    }

    [Theory]
    [InlineData("rogue.json", "\"hitDie\": 8", "\"hitDie\": 7", "class 'rogue': 'hitDie' must be 6, 8, 10 or 12 (a D6 to D12 Hit Point Die), not 7")]
    [InlineData("rogue.json", "\"choose\": 4", "\"choose\": 6", "class 'rogue': 'skillProficiencies.choose' must not be more than the 5 skills to choose from, not 6")]
    [InlineData("rogue.json", "\"primaryAbilities\": [\"dexterity\"]", "\"primaryAbilities\": [\"dex\"]","class 'rogue': 'primaryAbilities[0]' must be one of strength, dexterity, constitution, intelligence, wisdom, charisma, not \"dex\"")]
    [InlineData("rogue.json", "\"armorTraining\": [\"light\"]", "\"armorTraining\": [\"light\", \"light\"]", "class 'rogue': 'armorTraining[1]' repeats \"light\"")]
    [InlineData("rogue.json", "{ \"option\": \"B\", \"gp\": 100 }", "{ \"option\": \"C\", \"gp\": 100 }", "class 'rogue': 'startingEquipment[1].option' must be \"B\": options are lettered A, B, C in order, not \"C\"")]
    [InlineData("rogue.json", "{ \"option\": \"B\", \"gp\": 100 }", "{ \"option\": \"B\", \"gp\": 0 }", "class 'rogue': 'startingEquipment[1].items' must hold at least one item, or the option must give some gp")]
    [InlineData("rogue.json", "{ \"id\": \"dagger\", \"quantity\": 2 }", "{ \"id\": \"dagger\", \"quantity\": 0 }", "class 'rogue': 'startingEquipment[0].items[1].quantity' must be between 1 and 1000, not 0")]
    [InlineData("rogue.json", "{ \"id\": \"dagger\", \"quantity\": 2 }", "{ \"id\": \"greatsword\" }", "class 'rogue': 'startingEquipment[0].items[1].id' names an unknown item \"greatsword\" (no weapon, armor or gear has that id)")]
    [InlineData("rogue.json", "\"toolProficiencies\": [\"thieves-tools\"]", "\"toolProficiencies\": [\"dagger\"]", "class 'rogue': 'toolProficiencies[0]' names an unknown tool \"dagger\" (no gear has that id)")]
    [InlineData("rogue.json", "\"toolProficiencies\": [\"thieves-tools\"]", "\"toolProficiencies\": [\"thieves-tools\", \"thieves-tools\"]", "class 'rogue': 'toolProficiencies[1]' repeats \"thieves-tools\"")]
    [InlineData("rogue.json", "\"savingThrows\": [\"dexterity\", \"intelligence\"]", "\"savingThrows\": [\"dexterity\", \"intelligence\", \"charisma\"]", "class 'rogue': 'savingThrows' must list at most 2, not 3")]
    [InlineData("rogue.json", "\"savingThrows\": [\"dexterity\", \"intelligence\"]", "\"savingThrows\": [\"dexterity\"]", "class 'rogue': 'savingThrows' must list at least 2, not 1")]
    [InlineData("rogue.json", "\"primaryAbilities\": [\"dexterity\"]", "\"primaryAbilities\": [\"dexterity\", \"strength\", \"wisdom\"]", "class 'rogue': 'primaryAbilities' must list at most 2, not 3")]
    [InlineData("rogue.json", "{ \"option\": \"B\", \"gp\": 100 }", "{ \"option\": \"b\", \"gp\": 100 }", "class 'rogue': 'startingEquipment[1].option' must be one of A, B, C, not \"b\"")]
    [InlineData("elf.json", "\"speed\": 30", "\"speed\": 0","species 'elf': 'speed' must be between 5 and 300, not 0")]
    [InlineData("elf.json", "\"sizes\": [\"medium\"]", "\"sizes\": []", "species 'elf': 'sizes' must list at least 1, not 0")]
    [InlineData("elf.json", "\"id\": \"wood-elf\"", "\"id\": \"drow\"", "species 'elf': 'choice.options[1].id' repeats \"drow\"")]
    [InlineData("elf.json", "\"darkvision\": 120", "\"darkvision\": -1", "species 'elf': 'choice.options[0].darkvision' must be between 0 and 300, not -1")]
    [InlineData("sage.json", "[\"constitution\", \"intelligence\", \"wisdom\"]", "[\"constitution\", \"intelligence\"]", "background 'sage': 'abilityScores' must list exactly three different abilities, not 2")]
    [InlineData("sage.json", "[\"arcana\", \"history\"]", "[\"arcana\"]", "background 'sage': 'skillProficiencies' must list exactly two different skills, not 1")]
    [InlineData("sage.json", "\"id\": \"magic-initiate\", \"spellList\": \"wizard\"", "\"id\": \"lucky\"", "background 'sage': 'feat.id' names an unknown feat \"lucky\"")]
    [InlineData("sage.json", "\"id\": \"magic-initiate\", \"spellList\": \"wizard\"", "\"id\": \"magic-initiate\"", "background 'sage': 'feat.id' names \"magic-initiate\", which needs a spellList (cleric, druid, wizard)")]
    [InlineData("sage.json", "\"id\": \"magic-initiate\", \"spellList\": \"wizard\"", "\"id\": \"alert\", \"spellList\": \"wizard\"", "background 'sage': 'feat.id' gives a spellList but \"alert\" draws on none")]
    [InlineData("feats.json", "\"category\": \"origin\" }", "\"category\": \"general\" }", "feat 'alert': 'category' must be one of origin, not \"general\"")]
    public void Invalid_character_content_is_an_error_naming_the_entry_field_and_problem(string file, string good, string bad, string message)
    {
        var sources = Valid().ToList();
        var index = sources.FindIndex(s => s.Name == file);
        Assert.Contains(good, sources[index].Json);
        sources[index] = sources[index] with { Json = sources[index].Json.Replace(good, bad) };

        var result = ContentLoader.Load(sources, BehaviorRegistry.Empty);

        Assert.Null(result.Content);
        Assert.Equal([$"{file}, {message}"], result.Errors.Select(e => e.ToString()));
    }

    [Fact]
    public void References_between_entries_resolve_across_files_in_any_order()
    {
        Assert.Equal(Load(Valid()), Load(Valid().Reverse()));
    }

    [Fact]
    public void A_weapon_armor_and_gear_entry_may_not_share_an_id_since_equipment_names_items_by_id_alone()
    {
        var sources = Valid().Append(new ContentSource("more.json", """{ "gear": [ { "id": "dagger", "name": "Ceremonial Dagger", "srdPage": 96 } ] }"""));

        var result = ContentLoader.Load(sources, BehaviorRegistry.Empty);

        Assert.Equal(["more.json: the item id 'dagger' is used by more than one weapon, armor or gear entry"], result.Errors.Select(e => e.ToString()));
    }

    [Fact]
    public void A_species_that_gives_an_Origin_feat_needs_one_to_choose_from()
    {
        const string human = """{ "species": [ { "id": "human", "name": "Human", "srdPage": 86, "sizes": ["medium", "small"], "speed": 30, "originFeat": true } ] }""";
        Assert.True(ContentLoader.Load(Valid().Append(new ContentSource("human.json", human)), BehaviorRegistry.Empty).Succeeded);

        var result = ContentLoader.Load([new ContentSource("items.json", Items), new ContentSource("human.json", human)], BehaviorRegistry.Empty);

        Assert.Equal(
            ["human.json, species 'human': 'originFeat' gives an Origin feat of your choice, but no origin feat is loaded"],
            result.Errors.Select(e => e.ToString()));
    }

    [Fact]
    public void Product_Identity_is_caught_in_character_content_too()
    {
        var sources = Valid().Select(s => s.Name == "elf.json" ? s with { Json = s.Json.Replace("\"Trance\"", "\"Underdark Trance\"") } : s);

        var result = ContentLoader.Load(sources, BehaviorRegistry.Empty);

        Assert.Single(result.Errors);
        Assert.Contains("Underdark", result.Errors[0].Message);
    }

    private static IEnumerable<ContentSource> Valid() =>
    [
        new("items.json", Items), new("rogue.json", Rogue), new("elf.json", Elf), new("sage.json", Sage), new("feats.json", Feats),
    ];

    private static ContentCatalog Load(IEnumerable<ContentSource> sources)
    {
        var result = ContentLoader.Load(sources, BehaviorRegistry.Empty);
        Assert.True(result.Succeeded, result.Describe());
        return result.Content!;
    }
}
