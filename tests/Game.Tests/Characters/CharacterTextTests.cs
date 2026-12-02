using Game.Core;
using Game.Tui.Creation;

namespace Game.Tests.Characters;

/// <summary>The text the character creation screens show, from the shipped content.</summary>
public class CharacterTextTests
{
    private static readonly ContentCatalog Content = CharacterCreationTests.Content;

    [Fact]
    public void The_finished_character_sheet_shows_scores_hit_points_armor_class_feats_and_equipment()
    {
        var fighter = CharacterCreation.Create(Content, CharacterCreationTests.HumanFighter).Character!;

        Assert.Equal(
            """
            Level 1 Human Fighter, Soldier, Medium
            Str 17 (+3)  Dex 14 (+2)  Con 14 (+2)  Int 8 (-1)  Wis 10 (+0)  Cha 12 (+1)
            HP 12  AC 16  Speed 30 ft  no Darkvision  Proficiency +2
            Feats: Savage Attacker, Skilled
            Equipment: Chain Mail (worn), Greatsword (wielded), Flail, Javelin x8, Dungeoneer's Pack, Spear, Shortbow, Arrows x20, Gaming Set, Healer's Kit, Quiver, Traveler's Clothes
            Gold: 18 GP
            """.ReplaceLineEndings(),
            CharacterText.Sheet(fighter, Content).ReplaceLineEndings());
    }

    [Fact]
    public void A_shield_and_armor_are_marked_worn_and_a_species_option_is_named()
    {
        var cleric = CharacterCreation.Create(
            Content,
            new CharacterChoices("cleric", "tiefling", "acolyte", AbilityScoreMethod.StandardArray, new(14, 8, 13, 10, 15, 12), AbilityScoreRules.PlusTwoPlusOne(Ability.Wisdom, Ability.Charisma))
            {
                SpeciesOptionId = "infernal",
                Size = CreatureSize.Small,
            }).Character!;

        var sheet = CharacterText.Sheet(cleric, Content);

        Assert.StartsWith("Level 1 Tiefling (Infernal) Cleric, Acolyte, Small", sheet);
        Assert.Contains("Feats: Magic Initiate (Cleric)", sheet);
        Assert.Contains("Chain Shirt (worn), Shield (worn), Mace", sheet);
        Assert.Contains("Book (prayers)", sheet);
        Assert.Contains("Darkvision 60 ft", sheet);
    }

    [Fact]
    public void Choices_are_listed_with_what_they_give()
    {
        Assert.Equal("Fighter: d10 Hit Die, primary Strength or Dexterity", CharacterText.Class(Content.Classes.Single(c => c.Id == "fighter")));
        Assert.Equal("Dwarf: Speed 30 ft, Darkvision 120 ft", CharacterText.Species(Content.Species.Single(s => s.Id == "dwarf")));
        Assert.Equal("Halfling: Speed 30 ft, no Darkvision", CharacterText.Species(Content.Species.Single(s => s.Id == "halfling")));
        var elf = Content.Species.Single(s => s.Id == "elf").Choice!;
        Assert.Equal(["Drow: Darkvision 120 ft", "High Elf", "Wood Elf: Speed 35 ft"], elf.Options.Select(CharacterText.SpeciesOption));
        Assert.Equal(
            "Acolyte: Intelligence, Wisdom, Charisma; Magic Initiate (Cleric)",
            CharacterText.Background(Content.Backgrounds.Single(b => b.Id == "acolyte"), Content));
        var rogue = Content.Classes.Single(c => c.Id == "rogue");
        Assert.Equal(
            "A: Leather Armor, Dagger x2, Shortsword, Shortbow, Arrows x20, Quiver, Thieves' Tools, Burglar's Pack, 8 GP",
            CharacterText.EquipmentOption(rogue.StartingEquipment[0], Content));
        Assert.Equal("B: 100 GP", CharacterText.EquipmentOption(rogue.StartingEquipment[1], Content));
    }
}
