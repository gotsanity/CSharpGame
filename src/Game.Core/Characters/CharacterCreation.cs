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
        var armorClass = (armor is null ? 10 + dexterity : armor.ArmorClass + armor.DexterityBonus(dexterity))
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
            WieldedWeaponId = Wielded(content, @class, equipment, scores, holdsShield: shield is not null)?.Id,
        };
        return new CharacterResult(character, new ValueList<string>([]));
    }

    /// <summary>
    /// The melee weapon to attack with: proficient, one-handed when a Shield is held, and with the best average damage
    /// including the ability modifier it adds (Finesse: the better of Strength and Dexterity); the first on a tie.
    /// </summary>
    private static WeaponDefinition? Wielded(
        ContentCatalog content, ClassDefinition @class, List<EquipmentItem> equipment, AbilityScores scores, bool holdsShield)
    {
        var strength = AbilityScoreRules.Modifier(scores.Strength);
        var dexterity = AbilityScoreRules.Modifier(scores.Dexterity);
        WeaponDefinition? best = null;
        var bestDamage = int.MinValue;
        foreach (var item in equipment)
        {
            if (content.Weapons.FirstOrDefault(w => w.Id == item.ItemId) is not { } weapon
                || weapon.Kind != WeaponRange.Melee
                || !@class.WeaponProficiencies.Any(p => p.Covers(weapon))
                || (holdsShield && weapon.Properties.HasFlag(WeaponProperties.TwoHanded)))
            {
                continue;
            }

            var ability = weapon.Properties.HasFlag(WeaponProperties.Finesse) ? Math.Max(strength, dexterity) : strength;

            // Twice the average, so it stays a whole number: 1d4 + 1 averages 3.5.
            var damage = (weapon.Damage.Count * (weapon.Damage.Sides + 1)) + (2 * (weapon.Damage.Modifier + ability));
            if (damage > bestDamage)
            {
                (best, bestDamage) = (weapon, damage);
            }
        }

        return best;
    }

    private static void CheckBaseScores(CharacterChoices choices, List<string> errors)
    {
        if (AbilityScoreRules.Problem(choices.Method, choices.BaseScores) is { } problem)
        {
            errors.Add(problem);
        }
    }

    private static void CheckIncreases(BackgroundDefinition background, CharacterChoices choices, List<string> errors)
    {
        if (!AbilityScoreRules.IncreaseOptions(background.AbilityScores).Contains(choices.BackgroundIncreases))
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

        if (SpeciesFeatProblem(content, background, grant) is { } problem)
        {
            errors.Add(problem);
            return feats;
        }

        feats.Add(grant);
        return feats;
    }

    /// <summary>
    /// The Origin feats a species that gives one (the Human's Versatile) may take alongside a background: every Origin
    /// feat, once per spell list for one that draws on several, less what the background's own feat rules out (a feat
    /// that is not repeatable; Magic Initiate on the list the background already uses). In id order, then list order.
    /// </summary>
    public static ValueList<FeatGrant> SpeciesFeatChoices(ContentCatalog content, BackgroundDefinition background)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(background);
        return new ValueList<FeatGrant>(
            content.Feats
                .Where(f => f.Category == FeatCategory.Origin)
                .SelectMany(f => f.SpellLists.Count == 0 ? [new FeatGrant(f.Id)] : f.SpellLists.Select(l => new FeatGrant(f.Id, l)))
                .Where(g => SpeciesFeatProblem(content, background, g) is null));
    }

    /// <summary>Why a species' feat may not be taken alongside the background's, or null if it may.</summary>
    private static string? SpeciesFeatProblem(ContentCatalog content, BackgroundDefinition background, FeatGrant grant)
    {
        var feat = content.Feats.FirstOrDefault(f => f.Id == grant.FeatId);
        if (feat is null || feat.Category != FeatCategory.Origin)
        {
            return $"\"{grant.FeatId}\" is not an Origin feat.";
        }

        if (feat.SpellLists.Count > 0 && (grant.SpellList is not { } list || !feat.SpellLists.Contains(list)))
        {
            return $"{feat.Name} needs a spell list: one of {string.Join(", ", feat.SpellLists)}.";
        }

        if (feat.SpellLists.Count == 0 && grant.SpellList is not null)
        {
            return $"{feat.Name} draws on no spell list.";
        }

        if (background.Feat.FeatId != feat.Id)
        {
            return null;
        }

        if (!feat.Repeatable)
        {
            return $"{feat.Name} can be taken only once, and the {background.Name} background already gives it.";
        }

        return feat.SpellLists.Count > 0 && background.Feat.SpellList == grant.SpellList
            ? $"{feat.Name} taken again must use a different spell list than the {background.Name} background's {grant.SpellList}."
            : null;
    }

    private static EquipmentOption? Option(ValueList<EquipmentOption> options, EquipmentChoice letter, string owner, List<string> errors)
    {
        var option = options.FirstOrDefault(o => o.Option == letter);
        if (option is null)
        {
            errors.Add($"{owner} offers equipment options {string.Join(", ", options.Select(o => o.Option))}, not {letter}.");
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
}
