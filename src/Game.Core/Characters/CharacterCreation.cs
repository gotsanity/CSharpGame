using System.Globalization;

namespace Game.Core;

/// <summary>Either a created character or every reason the choices break the rules; never both.</summary>
public sealed record CharacterResult(Character? Character, ValueList<string> Errors)
{
    public bool Succeeded => Character is not null;
}

/// <summary>
/// Creates a level 1 character from the player's choices by the SRD 5.2.1 rules ("Character Creation", p. 19-23;
/// "Character Origins", p. 83-86): checks every choice against the content and works out scores, hit points, Armor
/// Class, Speed, darkvision, feats and starting equipment. Pure: the same content and choices always give the same
/// character.
/// </summary>
public static class CharacterCreation
{
    public static CharacterResult Create(ContentCatalog content, CharacterChoices choices)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(choices);

        var errors = new List<string>();
        var @class = content.Classes.FirstOrDefault(c => c.Id == choices.ClassId);
        var species = content.Species.FirstOrDefault(s => s.Id == choices.SpeciesId);
        var background = content.Backgrounds.FirstOrDefault(b => b.Id == choices.BackgroundId);
        if (@class is null)
        {
            errors.Add($"There is no class \"{choices.ClassId}\".");
        }

        if (species is null)
        {
            errors.Add($"There is no species \"{choices.SpeciesId}\".");
        }

        if (background is null)
        {
            errors.Add($"There is no background \"{choices.BackgroundId}\".");
        }

        CheckBaseScores(choices, errors);
        if (background is not null)
        {
            CheckIncreases(background, choices, errors);
        }

        var option = species is null ? null : CheckSpeciesOption(species, choices, errors);
        var size = species is null ? default : CheckSize(species, choices, errors);
        var feats = background is null || species is null ? [] : CheckFeats(content, background, species, choices, errors);
        var classEquipment = @class is null ? null : Option(@class.StartingEquipment, choices.ClassEquipment, $"The {@class.Name} class", errors);
        var backgroundEquipment = background is null ? null : Option(background.Equipment, choices.BackgroundEquipment, $"The {background.Name} background", errors);

        if (errors.Count > 0 || @class is null || species is null || background is null || classEquipment is null || backgroundEquipment is null)
        {
            return new CharacterResult(null, new ValueList<string>(errors));
        }

        var scores = choices.BaseScores.Plus(choices.BackgroundIncreases);
        var equipment = Merge(classEquipment.Items.Concat(backgroundEquipment.Items));
        var (armor, shield) = Worn(content, @class, equipment);
        var dexterity = AbilityScoreRules.Modifier(scores.Dexterity);
        var armorClass = (armor is null ? 10 + dexterity : armor.ArmorClass + Math.Min(dexterity, armor.MaxDexterityBonus ?? int.MaxValue))
            + (shield?.ArmorClass ?? 0);
        var speed = option?.SpeedFeet ?? species.SpeedFeet;
        if (armor is not null && armor.StrengthRequirement > scores.Strength)
        {
            speed -= 10;
        }

        var resistances = species.Resistances.ToList();
        if (option?.Resistance is { } resistance && !resistances.Contains(resistance))
        {
            resistances.Add(resistance);
        }

        var character = new Character
        {
            Choices = choices,
            ClassName = @class.Name,
            SpeciesName = species.Name,
            SpeciesOptionName = option?.Name,
            BackgroundName = background.Name,
            Size = size,
            Scores = scores,
            HitDie = @class.HitDie,
            HitPointMaximum = @class.HitDie + AbilityScoreRules.Modifier(scores.Constitution) + species.HitPointBonusPerLevel,
            ArmorClass = armorClass,
            SpeedFeet = speed,
            DarkvisionFeet = option?.DarkvisionFeet ?? species.DarkvisionFeet,
            Resistances = new ValueList<DamageType>(resistances),
            Feats = new ValueList<FeatGrant>(feats),
            Equipment = new ValueList<EquipmentItem>(equipment),
            Gold = classEquipment.Gold + backgroundEquipment.Gold,
            WornArmorId = armor?.Id,
            HoldsShield = shield is not null,
        };
        return new CharacterResult(character, new ValueList<string>([]));
    }

    private static void CheckBaseScores(CharacterChoices choices, List<string> errors)
    {
        var scores = choices.BaseScores;
        switch (choices.Method)
        {
            case AbilityScoreMethod.StandardArray when !AbilityScoreRules.IsStandardArray(scores):
                errors.Add($"The standard array assigns 15, 14, 13, 12, 10 and 8, one to each ability, not {Describe(scores)}.");
                break;
            case AbilityScoreMethod.PointBuy:
                if (AbilityScoreRules.PointCost(scores) is not { } cost)
                {
                    errors.Add($"Point buy allows scores from 8 to 15 only, not {Describe(scores)}.");
                }
                else if (cost > AbilityScoreRules.PointBuyBudget)
                {
                    errors.Add($"Point buy has {AbilityScoreRules.PointBuyBudget} points to spend, but {Describe(scores)} costs {cost}.");
                }

                break;
        }
    }

    private static void CheckIncreases(BackgroundDefinition background, CharacterChoices choices, List<string> errors)
    {
        var increases = AbilityScoreRules.Abilities.Select(a => (Ability: a, By: choices.BackgroundIncreases.Of(a))).Where(i => i.By != 0).ToList();
        var pattern = string.Join("+", increases.Select(i => i.By).OrderDescending());
        var allowed = increases.All(i => background.AbilityScores.Contains(i.Ability));
        if (!allowed || pattern is not ("2+1" or "1+1+1"))
        {
            errors.Add(
                $"The {background.Name} background increases {string.Join(", ", background.AbilityScores)}: one by 2 and another by 1, "
                + "or all three by 1.");
        }

        // No increase may raise a score above 20 (p. 21), but at level 1 none can: both methods cap base scores at 15.
    }

    private static SpeciesOption? CheckSpeciesOption(SpeciesDefinition species, CharacterChoices choices, List<string> errors)
    {
        if (species.Choice is not { } choice)
        {
            if (choices.SpeciesOptionId is not null)
            {
                errors.Add($"The {species.Name} species has no choice to make, but \"{choices.SpeciesOptionId}\" was chosen.");
            }

            return null;
        }

        var option = choice.Options.FirstOrDefault(o => o.Id == choices.SpeciesOptionId);
        if (option is null)
        {
            errors.Add($"Choose the {species.Name} species' {choice.Name}: one of {string.Join(", ", choice.Options.Select(o => o.Name))}.");
        }

        return option;
    }

    private static CreatureSize CheckSize(SpeciesDefinition species, CharacterChoices choices, List<string> errors)
    {
        if (choices.Size is { } size)
        {
            if (!species.Sizes.Contains(size))
            {
                errors.Add($"The {species.Name} species is {string.Join(" or ", species.Sizes)}, not {size}.");
            }

            return size;
        }

        if (species.Sizes.Count > 1)
        {
            errors.Add($"The {species.Name} species may be {string.Join(" or ", species.Sizes)}; choose one.");
        }

        return species.Sizes[0];
    }

    private static List<FeatGrant> CheckFeats(
        ContentCatalog content, BackgroundDefinition background, SpeciesDefinition species, CharacterChoices choices, List<string> errors)
    {
        var feats = new List<FeatGrant> { background.Feat };
        if (!species.OriginFeat)
        {
            if (choices.SpeciesFeat is not null)
            {
                errors.Add($"The {species.Name} species gives no feat, but \"{choices.SpeciesFeat.FeatId}\" was chosen.");
            }

            return feats;
        }

        if (choices.SpeciesFeat is not { } grant)
        {
            errors.Add($"The {species.Name} species gives an Origin feat of your choice; choose one.");
            return feats;
        }

        var feat = content.Feats.FirstOrDefault(f => f.Id == grant.FeatId);
        if (feat is null || feat.Category != FeatCategory.Origin)
        {
            errors.Add($"\"{grant.FeatId}\" is not an Origin feat.");
            return feats;
        }

        if (feat.SpellLists.Count > 0 && (grant.SpellList is not { } list || !feat.SpellLists.Contains(list)))
        {
            errors.Add($"{feat.Name} needs a spell list: one of {string.Join(", ", feat.SpellLists)}.");
            return feats;
        }

        if (feat.SpellLists.Count == 0 && grant.SpellList is not null)
        {
            errors.Add($"{feat.Name} draws on no spell list.");
            return feats;
        }

        if (feats.Any(f => f.FeatId == feat.Id))
        {
            if (!feat.Repeatable)
            {
                errors.Add($"{feat.Name} can be taken only once, and the {background.Name} background already gives it.");
                return feats;
            }

            if (feat.SpellLists.Count > 0 && feats.Any(f => f.FeatId == feat.Id && f.SpellList == grant.SpellList))
            {
                errors.Add($"{feat.Name} taken again must use a different spell list than the {background.Name} background's {grant.SpellList}.");
                return feats;
            }
        }

        feats.Add(grant);
        return feats;
    }

    private static EquipmentOption? Option(ValueList<EquipmentOption> options, string letter, string owner, List<string> errors)
    {
        var option = options.FirstOrDefault(o => o.Option == letter);
        if (option is null)
        {
            errors.Add($"{owner} offers equipment options {string.Join(", ", options.Select(o => o.Option))}, not \"{letter}\".");
        }

        return option;
    }

    /// <summary>Adds up quantities of the same item (and note), keeping the order items first appear in.</summary>
    private static List<EquipmentItem> Merge(IEnumerable<EquipmentItem> items)
    {
        var merged = new List<EquipmentItem>();
        foreach (var item in items)
        {
            var index = merged.FindIndex(m => m.ItemId == item.ItemId && m.Note == item.Note);
            if (index < 0)
            {
                merged.Add(item);
            }
            else
            {
                merged[index] = merged[index] with { Quantity = merged[index].Quantity + item.Quantity };
            }
        }

        return merged;
    }

    /// <summary>
    /// The armor and Shield the character puts on from its equipment: only those its class trains it with, since
    /// untrained armor hampers and an untrained Shield gives nothing (p. 92); of several suits, the highest base AC.
    /// </summary>
    private static (ArmorDefinition? Armor, ArmorDefinition? Shield) Worn(ContentCatalog content, ClassDefinition @class, List<EquipmentItem> equipment)
    {
        var trained = equipment
            .Select(i => content.Armor.FirstOrDefault(a => a.Id == i.ItemId))
            .OfType<ArmorDefinition>()
            .Where(a => @class.ArmorTraining.Contains(a.Category))
            .ToList();
        var armor = trained.Where(a => a.Category != ArmorCategory.Shield).OrderByDescending(a => a.ArmorClass).FirstOrDefault();
        var shield = trained.FirstOrDefault(a => a.Category == ArmorCategory.Shield);
        return (armor, shield);
    }

    private static string Describe(AbilityScores scores) =>
        string.Join(", ", AbilityScoreRules.Abilities.Select(a => scores.Of(a).ToString(CultureInfo.InvariantCulture)));
}
