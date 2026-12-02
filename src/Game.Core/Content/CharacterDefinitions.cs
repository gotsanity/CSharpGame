namespace Game.Core;

/// <summary>The six abilities, in the SRD's order.</summary>
public enum Ability
{
    Strength,
    Dexterity,
    Constitution,
    Intelligence,
    Wisdom,
    Charisma,
}

/// <summary>The SRD 5.2.1 skills (p. 9).</summary>
public enum Skill
{
    Acrobatics,
    AnimalHandling,
    Arcana,
    Athletics,
    Deception,
    History,
    Insight,
    Intimidation,
    Investigation,
    Medicine,
    Nature,
    Perception,
    Performance,
    Persuasion,
    Religion,
    SleightOfHand,
    Stealth,
    Survival,
}

/// <summary>The spell lists a feat such as Magic Initiate can draw on.</summary>
public enum SpellList
{
    Cleric,
    Druid,
    Wizard,
}

public enum FeatCategory
{
    Origin,
}

/// <summary>An item a starting-equipment package holds, by the id of a weapon, armor or gear entry.</summary>
/// <param name="ItemId">The id of a weapon, an armor or a gear entry.</param>
/// <param name="Quantity">How many; at least 1.</param>
/// <param name="Note">What the SRD adds in brackets, e.g. "prayers" for Book (prayers); null for none.</param>
public sealed record EquipmentItem(string ItemId, int Quantity = 1, string? Note = null);

/// <summary>The SRD's letters for starting-equipment options ("Choose A, B, or C"); no class or background offers more.</summary>
public enum EquipmentChoice
{
    A,
    B,
    C,
}

/// <summary>One lettered choice of starting equipment: a package of items and coins, or coins alone.</summary>
/// <param name="Option">The SRD's letter for it.</param>
/// <param name="Gold">Gold pieces (GP) the option gives.</param>
public sealed record EquipmentOption(EquipmentChoice Option, ValueList<EquipmentItem> Items, int Gold);

/// <summary>How many skills a class lets you choose, and from which.</summary>
public sealed record SkillChoice(int Count, ValueList<Skill> From);

/// <summary>
/// Proficiency with a category of weapons, optionally only those with at least one of some properties (the Rogue's
/// "Martial weapons that have the Finesse or Light property").
/// </summary>
/// <param name="WithAnyProperty">None for every weapon of the category.</param>
public sealed record WeaponProficiency(WeaponCategory Category, WeaponProperties WithAnyProperty = WeaponProperties.None)
{
    public bool Covers(WeaponDefinition weapon) =>
        weapon.Category == Category && (WithAnyProperty == WeaponProperties.None || (weapon.Properties & WithAnyProperty) != 0);
}

/// <summary>
/// A class as far as a level 1 character needs it: its core traits table. Class features, subclasses and higher
/// levels come with the class tickets.
/// </summary>
/// <param name="PrimaryAbilities">The primary ability, or either of two ("Strength or Dexterity").</param>
/// <param name="HitDie">Sides of the Hit Point Die, e.g. 10 for D10. Level 1 hit points are its maximum plus the Con modifier (p. 22).</param>
/// <param name="ArmorTraining">The armor categories (and Shield) the class is trained with.</param>
/// <param name="ToolProficiencies">Gear ids of tools the class is proficient with.</param>
/// <param name="StartingEquipment">The lettered choices, in the SRD's order.</param>
public sealed record ClassDefinition(
    string Id,
    string Name,
    int SrdPage,
    ValueList<Ability> PrimaryAbilities,
    int HitDie,
    ValueList<Ability> SavingThrows,
    SkillChoice Skills,
    ValueList<WeaponProficiency> WeaponProficiencies,
    ValueList<ArmorCategory> ArmorTraining,
    ValueList<string> ToolProficiencies,
    ValueList<EquipmentOption> StartingEquipment);

/// <summary>
/// One option of a species' choice (an Elven Lineage, a Draconic Ancestry and so on). Null overrides leave the
/// species' own value.
/// </summary>
/// <param name="SpeedFeet">The Speed it gives in place of the species' (Wood Elf: 35); null to keep it.</param>
/// <param name="DarkvisionFeet">The Darkvision range it gives in place of the species' (Drow: 120); null to keep it.</param>
/// <param name="Resistance">A damage type it gives Resistance to; null for none.</param>
public sealed record SpeciesOption(string Id, string Name, int? SpeedFeet = null, int? DarkvisionFeet = null, DamageType? Resistance = null);

/// <summary>A choice a species makes you make once, such as Elven Lineage, and its options.</summary>
public sealed record SpeciesChoice(string Name, ValueList<SpeciesOption> Options);

/// <summary>A species from "Character Origins", as far as a level 1 character needs it.</summary>
/// <param name="Sizes">The sizes it may be: one, or Medium and Small to choose from.</param>
/// <param name="DarkvisionFeet">Darkvision range in feet; 0 for none.</param>
/// <param name="Resistances">Damage types the species itself resists (a Dwarf's Poison).</param>
/// <param name="HitPointBonusPerLevel">Extra hit points per level (Dwarven Toughness: 1).</param>
/// <param name="OriginFeat">Whether it gives an Origin feat of your choice (the Human's Versatile).</param>
/// <param name="Choice">The choice it asks for, if any (lineage, ancestry or legacy).</param>
/// <param name="Traits">Its special traits by name, for display; what each does arrives with the slice that uses it.</param>
public sealed record SpeciesDefinition(
    string Id,
    string Name,
    int SrdPage,
    ValueList<CreatureSize> Sizes,
    int SpeedFeet,
    int DarkvisionFeet,
    ValueList<DamageType> Resistances,
    int HitPointBonusPerLevel,
    bool OriginFeat,
    SpeciesChoice? Choice,
    ValueList<string> Traits);

/// <summary>A feat as given: which feat, and for Magic Initiate which spell list.</summary>
public sealed record FeatGrant(string FeatId, SpellList? SpellList = null);

/// <summary>A feat. Only what choosing it needs so far; its benefits arrive with the slices that use them.</summary>
/// <param name="SpellLists">The spell lists it draws on, one chosen when it is taken (Magic Initiate); empty for none.</param>
public sealed record FeatDefinition(
    string Id, string Name, int SrdPage, FeatCategory Category, bool Repeatable, ValueList<SpellList> SpellLists);

/// <summary>A background: three abilities it can raise, its Origin feat, proficiencies and starting equipment.</summary>
/// <param name="AbilityScores">The three abilities its increases may go to.</param>
/// <param name="ToolProficiency">A gear id of the tool it is proficient with.</param>
public sealed record BackgroundDefinition(
    string Id,
    string Name,
    int SrdPage,
    ValueList<Ability> AbilityScores,
    FeatGrant Feat,
    ValueList<Skill> SkillProficiencies,
    string ToolProficiency,
    ValueList<EquipmentOption> Equipment);

/// <summary>A piece of adventuring gear or a tool: anything a character can carry that is not a weapon or an armor.</summary>
public sealed record GearDefinition(string Id, string Name, int SrdPage);
