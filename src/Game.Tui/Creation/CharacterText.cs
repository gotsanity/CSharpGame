using System.Globalization;
using System.Text;
using Game.Core;

namespace Game.Tui.Creation;

/// <summary>Plain text for the character creation screens: choices to pick from, and the finished character.</summary>
public static class CharacterText
{
    private static readonly string[] AbilityShortNames = ["Str", "Dex", "Con", "Int", "Wis", "Cha"];

    /// <summary>A class as a list line, e.g. "Fighter: d10 Hit Die, primary Strength or Dexterity".</summary>
    public static string Class(ClassDefinition @class)
    {
        ArgumentNullException.ThrowIfNull(@class);
        return $"{@class.Name}: d{@class.HitDie} Hit Die, primary {string.Join(" or ", @class.PrimaryAbilities)}";
    }

    /// <summary>A species as a list line, e.g. "Dwarf: Speed 30 ft, Darkvision 120 ft".</summary>
    public static string Species(SpeciesDefinition species)
    {
        ArgumentNullException.ThrowIfNull(species);
        return $"{species.Name}: Speed {species.SpeedFeet} ft, {Darkvision(species.DarkvisionFeet)}";
    }

    /// <summary>A species option as a list line, naming only what it changes, e.g. "Wood Elf: Speed 35 ft".</summary>
    public static string SpeciesOption(SpeciesOption option)
    {
        ArgumentNullException.ThrowIfNull(option);
        var effects = new List<string>();
        if (option.SpeedFeet is { } speed)
        {
            effects.Add($"Speed {speed} ft");
        }

        if (option.DarkvisionFeet is { } darkvision)
        {
            effects.Add(Darkvision(darkvision));
        }

        if (option.Resistance is { } resistance)
        {
            effects.Add($"Resistance to {resistance} damage");
        }

        return effects.Count == 0 ? option.Name : $"{option.Name}: {string.Join(", ", effects)}";
    }

    /// <summary>A background as a list line, e.g. "Soldier: Strength, Dexterity, Constitution; Savage Attacker".</summary>
    public static string Background(BackgroundDefinition background, ContentCatalog content)
    {
        ArgumentNullException.ThrowIfNull(background);
        return $"{background.Name}: {string.Join(", ", background.AbilityScores)}; {Feat(background.Feat, content)}";
    }

    /// <summary>A feat as given, e.g. "Magic Initiate (Cleric)".</summary>
    public static string Feat(FeatGrant grant, ContentCatalog content)
    {
        ArgumentNullException.ThrowIfNull(grant);
        ArgumentNullException.ThrowIfNull(content);
        var name = content.Feats.FirstOrDefault(f => f.Id == grant.FeatId)?.Name ?? grant.FeatId;
        return grant.SpellList is { } list ? $"{name} ({list})" : name;
    }

    /// <summary>An equipment option, e.g. "A: Leather Armor, Dagger x2, 8 GP" or "B: 100 GP".</summary>
    public static string EquipmentOption(EquipmentOption option, ContentCatalog content)
    {
        ArgumentNullException.ThrowIfNull(option);
        return $"{option.Option}: {string.Join(", ", option.Items.Select(i => Item(i, content)).Append($"{option.Gold} GP"))}";
    }

    /// <summary>An item and how many, e.g. "Javelin x8" or "Book (prayers)".</summary>
    public static string Item(EquipmentItem item, ContentCatalog content)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(content);
        var text = content.ItemName(item.ItemId) ?? item.ItemId;
        if (item.Note is { } note)
        {
            text += $" ({note})";
        }

        return item.Quantity > 1 ? $"{text} x{item.Quantity}" : text;
    }

    /// <summary>Six scores with their modifiers, e.g. "Str 17 (+3)  Dex 14 (+2)  ...".</summary>
    public static string Scores(AbilityScores scores)
    {
        ArgumentNullException.ThrowIfNull(scores);
        return string.Join(
            "  ",
            AbilityScoreRules.Abilities.Select((a, i) => $"{AbilityShortNames[i]} {scores.Of(a)} ({Signed(AbilityScoreRules.Modifier(scores.Of(a)))})"));
    }

    /// <summary>The finished character, as the last creation screen shows it.</summary>
    public static string Sheet(Character character, ContentCatalog content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var species = character.SpeciesOptionName is { } option ? $"{character.SpeciesName} ({option})" : character.SpeciesName;
        var sheet = new StringBuilder();
        sheet.AppendLine(CultureInfo.InvariantCulture, $"Level {character.Level} {species} {character.ClassName}, {character.BackgroundName}, {character.Size}");
        sheet.AppendLine(Scores(character.Scores));
        sheet.AppendLine(
            CultureInfo.InvariantCulture,
            $"HP {character.HitPointMaximum}  AC {character.ArmorClass}  Speed {character.SpeedFeet} ft  {Darkvision(character.DarkvisionFeet)}  Proficiency {Signed(character.ProficiencyBonus)}");
        sheet.AppendLine(CultureInfo.InvariantCulture, $"Feats: {string.Join(", ", character.Feats.Select(f => Feat(f, content)))}");
        bool Worn(EquipmentItem item) =>
            item.ItemId == character.WornArmorId
            || (character.HoldsShield && content.Armor.Any(a => a.Id == item.ItemId && a.Category == ArmorCategory.Shield));
        var items = character.Equipment.Select(i => Item(i, content) + (Worn(i) ? " (worn)" : i.ItemId == character.WieldedWeaponId ? " (wielded)" : ""));
        sheet.AppendLine(CultureInfo.InvariantCulture, $"Equipment: {string.Join(", ", items.DefaultIfEmpty("none"))}");
        sheet.Append(CultureInfo.InvariantCulture, $"Gold: {character.Gold} GP");
        return sheet.ToString();
    }

    private static string Darkvision(int feet) => feet > 0 ? $"Darkvision {feet} ft" : "no Darkvision";

    private static string Signed(int value) => value >= 0 ? $"+{value}" : value.ToString(CultureInfo.InvariantCulture);
}
