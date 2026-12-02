namespace Game.Core;

/// <summary>
/// What the player fights with: ability scores, proficiency bonus, hit points and gear. <see cref="Of"/> builds it from
/// a created character; <see cref="Default"/> is the fixed loadout of a run created without one.
/// </summary>
/// <param name="HitPoints">Hit point maximum; the player starts with all of them.</param>
/// <param name="Weapon">The weapon it attacks with; null for an Unarmed Strike.</param>
/// <param name="Armor">The armor it wears; null for none (AC 10 + Dexterity modifier).</param>
/// <param name="Shield">A Shield carried in the other hand; null for none.</param>
public sealed record PlayerLoadout(
    AbilityScores Abilities, int ProficiencyBonus, int HitPoints, WeaponDefinition? Weapon, ArmorDefinition? Armor, ArmorDefinition? Shield)
{
    /// <summary>
    /// A level 1 fighter: the standard array with a background's +2 Strength and +1 Constitution, 12 hit points
    /// (10 + Con), and from the content a Longsword, Chain Mail and a Shield, each only if the content has it.
    /// </summary>
    public static PlayerLoadout Default(ContentCatalog content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var abilities = new AbilityScores(Strength: 17, Dexterity: 14, Constitution: 14, Intelligence: 8, Wisdom: 12, Charisma: 10);
        return new PlayerLoadout(
            abilities,
            ProficiencyBonus: 2,
            HitPoints: 10 + Modifier(abilities.Constitution),
            content.Weapons.FirstOrDefault(w => w.Id == "longsword"),
            content.Armor.FirstOrDefault(a => a.Id == "chain-mail"),
            content.Armor.FirstOrDefault(a => a.Id == "shield"));
    }

    /// <summary>
    /// What a created character fights with: its final scores, Proficiency Bonus and hit point maximum, the weapon it
    /// wields (an Unarmed Strike if none), and the armor and Shield it wears. Only weapons the class is proficient
    /// with are wielded, so the attack always adds the Proficiency Bonus.
    /// </summary>
    public static PlayerLoadout Of(Character character, ContentCatalog content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        return new PlayerLoadout(
            character.Scores,
            character.ProficiencyBonus,
            character.HitPointMaximum,
            content.Weapons.FirstOrDefault(w => w.Id == character.WieldedWeaponId),
            content.Armor.FirstOrDefault(a => a.Id == character.WornArmorId),
            character.HoldsShield ? content.Armor.FirstOrDefault(a => a.Category == ArmorCategory.Shield && character.Equipment.Any(i => i.ItemId == a.Id)) : null);
    }

    /// <summary>
    /// SRD 5.2.1 armor class: the armor's base plus the Dexterity it allows (all of it in Light armor, up to +2 but any
    /// penalty in Medium, none in Heavy), plus the Shield; 10 + Dexterity without armor.
    /// </summary>
    public int ArmorClass
    {
        get
        {
            var dexterity = Modifier(Abilities.Dexterity);
            var body = Armor is { } armor ? armor.ArmorClass + armor.DexterityBonus(dexterity) : 10 + dexterity;
            return body + (Shield?.ArmorClass ?? 0);
        }
    }

    /// <summary>The ability modifier for a score: (score - 10) / 2, rounded down.</summary>
    public static int Modifier(int score) => (score / 2) - 5;

    internal CombatStats Stats() => new(ArmorClass, HitPoints, Attack()) { InitiativeBonus = Modifier(Abilities.Dexterity) };

    /// <summary>
    /// A weapon attack with proficiency: Strength, or the better of Strength and Dexterity for a Finesse weapon.
    /// Without a weapon, an Unarmed Strike: 1 + Strength modifier Bludgeoning damage.
    /// </summary>
    private AttackProfile Attack()
    {
        var strength = Modifier(Abilities.Strength);
        if (Weapon is not { } weapon)
        {
            return new AttackProfile("Unarmed Strike", strength + ProficiencyBonus, new Dice(0, 1, 1 + strength), DamageType.Bludgeoning, 1, null);
        }

        var ability = weapon.Properties.HasFlag(WeaponProperties.Finesse)
            ? Math.Max(strength, Modifier(Abilities.Dexterity))
            : strength;
        var reachTiles = weapon.Properties.HasFlag(WeaponProperties.Reach) ? 2 : 1;
        return new AttackProfile(
            weapon.Name, ability + ProficiencyBonus, weapon.Damage with { Modifier = weapon.Damage.Modifier + ability }, weapon.DamageType, reachTiles, null);
    }
}

/// <summary>A melee attack as the rules resolve it.</summary>
/// <param name="Bonus">Everything added to the d20.</param>
/// <param name="Damage">Damage on a hit, modifier included.</param>
/// <param name="ReachTiles">How many tiles away it reaches (king's-move distance).</param>
/// <param name="AdvantageDamage">Extra dice of damage when the attack roll had Advantage; null for none.</param>
internal sealed record AttackProfile(string Name, int Bonus, Dice Damage, DamageType DamageType, int ReachTiles, Dice? AdvantageDamage)
{
    public static AttackProfile? MeleeOf(MonsterDefinition monster) =>
        monster.Attacks.FirstOrDefault(a => a.IsMelee) is { } attack
            ? new AttackProfile(attack.Name, attack.AttackBonus, attack.Damage, attack.DamageType, Math.Max(1, attack.ReachFeet / Vision.FeetPerTile), attack.AdvantageDamage)
            : null;
}

/// <summary>What a creature fights with: its armor class, hit point maximum and melee attack (null for none).</summary>
internal sealed record CombatStats(int ArmorClass, int HitPoints, AttackProfile? Attack)
{
    /// <summary>What it adds to its initiative roll: its Dexterity modifier.</summary>
    public int InitiativeBonus { get; init; }

    public static CombatStats Of(MonsterDefinition monster) =>
        new(monster.ArmorClass, monster.HitPoints, AttackProfile.MeleeOf(monster)) { InitiativeBonus = PlayerLoadout.Modifier(monster.Abilities.Dexterity) };
}
